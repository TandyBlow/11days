using System;
using System.Collections.Generic;

namespace EconomyR3
{
    public class ER3EffectSource
    {
        public string key, bid;
        public int uid;
        public double value;
        public ER3EffectSource(string key, int uid, string bid, double value = 0)
        {
            this.key = key; this.uid = uid; this.bid = bid; this.value = value;
        }
    }

    public class ER3Buffs
    {
        public double pop, income_ps, life_ps, demand_ps, goods_ps;
        public bool coast;
        public double scenery;
        public double mult = 1.0;
        public Dictionary<string, double> breakdown = new Dictionary<string, double>();
        public Dictionary<string, double> breakdown_pop = new Dictionary<string, double>();
        public double price, sales_ps, dist, night_mult = 1.0;
        public bool refund, accessible;
        public double yield, cycle, first, farm_n;
        public string crop;
    }

    public class ER3Building
    {
        public int uid;
        public string bid;
        public ER3BuildingDef d;
        public int x, y, w, h;
        public int rot; // orientation bit for swap-footprint decorations
        public int state; // 0 construction, 1 open
        public double finish_at, paid;
        public double down_until = -1.0, restock_at = -1.0, moved_at = -1.0, shortage_t;
        public string crop;
        public double? next_yield;
        public bool stocked_out, shortage_active, accessible, is_road, is_gift, is_true;
        public List<int> road_cells;
        public List<ER3EffectSource> sources = new List<ER3EffectSource>();
        public HashSet<string> effects = new HashSet<string>();
        public ER3Buffs b = new ER3Buffs();
        public double income_total, day_income;
        public int build_stage, build_stages;
        public double stage_until, stage_wall_until;
        public int crop_phase;
        public double ripe_at;
        public int shop_phase;
        public double lot_goods, open_at, pending_income;
        public double next_income_at;
        public int pending_cycles;
        public bool income_ready;
    }

    public class ER3Exception : Exception
    {
        public ER3Exception(string msg) : base(msg) { }
    }

    public partial class ER3Engine
    {
        public const double EPS = 1e-9;
        public const int INF = 1000000000;
        public static int RecomputeCount, CloneCount;

        public ER3Map map;
        public ER3Config config;
        public int w, h;
        public byte[] cells;
        public byte[] wdist;
        public ER3Rules rules;
        public bool manual;
        public Dictionary<string, int> stats_actions = new Dictionary<string, int>();
        public ER3ManualRules ManualRules => config.manual ?? (config.manual = new ER3ManualRules());
        public bool ng;
        public bool free_mode;
        public bool ledger_on;
        public List<Dictionary<string, object>> ledger;

        public int t = 0;
        public int day = 1;
        public double funds, stock;
        public int[] occ;
        public int[] road_at;
        public List<ER3Building> buildings = new List<ER3Building>();
        public Dictionary<int, ER3Building> by_uid = new Dictionary<int, ER3Building>();
        public int next_uid = 1;
        public ER3Building fountain;
        public bool dirty = true, dirty_routes = true;
        public Dictionary<int, List<int[]>> routes = new Dictionary<int, List<int[]>>(); // r.uid -> [dist, suid]
        public bool[] inRoot;
        public Dictionary<int, List<int>> adj_road = new Dictionary<int, List<int>>();
        public List<ER3Building> active_res = new List<ER3Building>();
        public List<ER3Building> active_shop = new List<ER3Building>();
        public List<ER3Building> active_prod = new List<ER3Building>();
        public List<ER3Building> active_public = new List<ER3Building>();
        public List<ER3Building> active_scenery = new List<ER3Building>();
        public Dictionary<int, bool> coast = new Dictionary<int, bool>();
        public List<KeyValuePair<int, int>> cap_sources = new List<KeyValuePair<int, int>>();
        public double cap;

        public int actions, failed_actions;
        public double acted_at = -1e9;
        public string last_status;
        public double wait_can_buy, wait_broke;
        public int saving_ticks, idle_ticks, cooldown_ticks, observing_ticks;
        public bool softlock;
        public List<Dictionary<string, object>> events = new List<Dictionary<string, object>>();
        public Dictionary<string, object> day_stats;
        public List<Dictionary<string, object>> daily = new List<Dictionary<string, object>>();
        public bool tick_log_enabled;
        public List<double[]> tick_log;
        public List<KeyValuePair<double, int>> pending = new List<KeyValuePair<double, int>>();
        public double next_order_at;
        public HashSet<string> built_days = new HashSet<string>();
        public Dictionary<string, int> first_build_day = new Dictionary<string, int>();
        public HashSet<string> true_built_days = new HashSet<string>();
        public Dictionary<string, int> true_first_day = new Dictionary<string, int>();
        public Dictionary<string, int> bought_normal = new Dictionary<string, int>();
        public Dictionary<string, int> bought_true = new Dictionary<string, int>();
        public int true_res_shop_bought, normal_res_shop_bought;
        public double true_spend, normal_spend;
        public Dictionary<int, object> day_snapshots = new Dictionary<int, object>();
        public bool snapshot_days;
        public double min_entry = INF;
        public int shortage_events;
        public double max_shortage_streak;
        public int stockout_events, restock_events, waste_events;
        public int last_waste_t = -999;
        public Dictionary<string, int> trigger_effect_days = new Dictionary<string, int>();
        public Dictionary<string, int> trigger_events = new Dictionary<string, int>();
        public Dictionary<string, double> flow = NewFlow();
        public (int conn, int total) evac_counts;

        public static Dictionary<string, double> NewFlow()
        {
            return new Dictionary<string, double>
            {
                ["spend"] = 0, ["spend_true"] = 0, ["spend_normal"] = 0, ["refund"] = 0,
                ["income_res"] = 0, ["income_shop"] = 0,
                ["goods_in"] = 0, ["goods_harbor"] = 0, ["goods_refund"] = 0,
                ["goods_life"] = 0, ["goods_sold"] = 0, ["goods_waste"] = 0,
                ["life_short"] = 0, ["demand_unsold"] = 0,
            };
        }

        public ER3Engine(ER3Map map, ER3Config config, int playthrough = 1, bool ledger = false, bool init_fountain = true)
        {
            this.map = map;
            this.config = config;
            this.w = map.w;
            this.h = map.h;
            this.cells = map.cells;
            this.wdist = map.waterDist;
            this.rules = config.rules;
            this.r12 = config.r12;
            this.manual = config.manual != null && config.manual.enabled;
            this.ng = playthrough == 2;
            this.ledger_on = ledger;
            this.ledger = ledger ? new List<Dictionary<string, object>>() : null;
            this.funds = rules.initial_funds;
            this.stock = rules.initial_goods;
            this.occ = new int[w * h];
            this.road_at = new int[w * h];
            for (int i = 0; i < occ.Length; i++) { occ[i] = -1; road_at[i] = -1; }
            this.cap = rules.base_cap;
            this.inRoot = new bool[w * h];
            NewDayStats();
            if (init_fountain)
            {
                var fb = Place("fountain", map.fountainX, map.fountainY, free: true, quiet: true, active: true);
                if (fb == null) throw new ER3Exception("fountain cannot be placed on " + map.kind + ":" + map.fountainX + "," + map.fountainY);
                fountain = fb;
            }
            min_entry = CalcMinEntry();
            if (init_fountain) Recompute();
            R124RecordUnlocks();
        }

        // ---------- stats helpers ----------
        public Dictionary<string, object> NewDayStats(double startStockExtra = 0.0, double startFundsExtra = 0.0)
        {
            var ds = new Dictionary<string, object>
            {
                ["gross_res"] = 0.0, ["gross_shop"] = 0.0, ["spend"] = 0.0, ["refund"] = 0.0,
                ["prod"] = 0.0, ["harbor_goods"] = 0.0, ["bakery_refund"] = 0.0,
                ["life"] = 0.0, ["sold"] = 0.0, ["waste"] = 0.0, ["life_short"] = 0.0,
                ["unsold"] = 0.0, ["shortage_seconds"] = 0.0, ["shortage_events"] = 0,
                ["actions"] = 0, ["failed_actions"] = 0,
                ["wait_can_buy"] = 0.0, ["wait_broke"] = 0.0,
                ["saving_ticks"] = 0, ["idle_ticks"] = 0, ["cooldown_ticks"] = 0, ["observing_ticks"] = 0,
                ["start_funds"] = funds + startFundsExtra, ["start_stock"] = stock + startStockExtra,
                ["start_pop"] = TotalPop(), ["start_buildings"] = buildings.Count,
                ["start_area"] = TotalArea(),
                ["wait_ticks"] = 0, ["active_ticks"] = 0,
                ["clicks_build"] = 0, ["plants"] = 0, ["harvests"] = 0, ["restocks"] = 0, ["collects"] = 0,
                ["pending_buildings"] = 0,
                ["prod_by_type"] = new Dictionary<string, double>(), ["sold_by_type"] = new Dictionary<string, double>(),
                ["income_by_type"] = new Dictionary<string, double>(), ["spend_by_type"] = new Dictionary<string, double>(),
                ["bought_normal"] = new Dictionary<string, int>(), ["bought_true"] = new Dictionary<string, int>(),
            };
            day_stats = ds;
            foreach (var b in buildings) b.day_income = 0.0;
            return ds;
        }

        double Ds(string k) => Convert.ToDouble(day_stats[k]);
        int DsInt(string k) => Convert.ToInt32(day_stats[k]);
        void DsSet(string k, object v) => day_stats[k] = v;
        void DsAdd(string k, double v) => day_stats[k] = Convert.ToDouble(day_stats[k]) + v;
        void DsInc(string k) => day_stats[k] = Convert.ToInt32(day_stats[k]) + 1;
        void DsMapAdd(string k, string bid, double v)
        {
            var m = (Dictionary<string, double>)day_stats[k];
            m.TryGetValue(bid, out double cur);
            m[bid] = cur + v;
        }
        void DsMapInc(string k, string bid)
        {
            var m = (Dictionary<string, int>)day_stats[k];
            m.TryGetValue(bid, out int cur);
            m[bid] = cur + 1;
        }

        public void LogEvent(string kind, Dictionary<string, object> kw = null)
        {
            if (events.Count >= 5000) return;
            var e = kw ?? new Dictionary<string, object>();
            e["t"] = t; e["day"] = day; e["kind"] = kind;
            events.Add(e);
        }

        public void LedgerAdd(string kind, double cash = 0, double goods = 0, string note = "")
        {
            if (kind == "build" || kind == "road" || kind == "move") flow["spend"] += Math.Max(0.0, -cash);
            if (ledger != null)
                ledger.Add(new Dictionary<string, object>
                {
                    ["t"] = t, ["day"] = day, ["kind"] = kind,
                    ["cash"] = Math.Round(cash, 6), ["goods"] = Math.Round(goods, 6), ["note"] = note,
                });
        }

        void EventCount(string key, int n = 1)
        {
            trigger_events.TryGetValue(key, out int cur);
            trigger_events[key] = cur + n;
        }

        // ---------- queries ----------
        public ER3BuildingDef Def(string bid) => config.byId.TryGetValue(bid, out var d) ? d : null;

        public bool TrueAllowed(string bid)
        {
            var d = Def(bid);
            return ng && d != null && (d.cat == "residence" || d.cat == "commerce") && !d.gift;
        }

        public double? UnitCost(string bid, bool is_true = false)
        {
            var d = config.byId[bid];
            if (is_true)
            {
                if (!TrueAllowed(bid)) return null;
                return Math.Floor(d.cost * rules.ng_mult + 0.5);
            }
            return d.cost;
        }

        public bool Unlocked(string bid)
        {
            if (free_mode) return true;
            var d = config.byId[bid];
            if (d.ng_only && !ng) return false;
            if (Prog == null) return d.day <= day;
            return ProgressionUnlocked(bid);
        }

        public List<string> UnlockedTypes()
        {
            var list = new List<string>();
            foreach (var b in config.buildings) if (Unlocked(b.id)) list.Add(b.id);
            return list;
        }

        public void NoteFailed()
        {
            failed_actions++;
            if (day_stats != null) DsInc("failed_actions");
        }

        public void SetStatus(string s) { last_status = s; }

        public void MarkActed() { acted_at = t; }

        public ER3Building BuildingAt(int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return null;
            int u = occ[y * w + x];
            return u >= 0 && by_uid.TryGetValue(u, out var b) ? b : null;
        }

        public int TotalPop()
        {
            double s = 0;
            foreach (var b in active_res) s += b.b.pop;
            return (int)Math.Floor(s + 1e-9);
        }

        public int TotalArea()
        {
            int s = 0;
            foreach (var b in buildings) s += b.w * b.h;
            return s;
        }

        public double InventoryCap()
        {
            double c = rules.base_cap;
            foreach (var b in buildings)
            {
                if (b.bid == "fountain" && b.state == 1) c += rules.fountain_cap;
                if (b.bid == "market" && b.state == 1) c += rules.market_cap;
            }
            if (R12) c += combo_cap_bonus;
            return c;
        }

        public double MinEntryCost() => CalcMinEntry();

        double CalcMinEntry()
        {
            double best = INF;
            foreach (var d in config.buildings)
            {
                if (d.gift || d.cat == "road") continue;
                if (Unlocked(d.id))
                {
                    double c = UnitCost(d.id).Value;
                    if (c < best) best = c;
                }
            }
            return best;
        }

        // ---------- geometry ----------
        public static void RectGap(int x1, int y1, int w1, int h1, int x2, int y2, int w2, int h2, out int gx, out int gy)
        {
            gx = Math.Max(0, Math.Max(x1, x2) - Math.Min(x1 + w1, x2 + w2));
            gy = Math.Max(0, Math.Max(y1, y2) - Math.Min(y1 + h1, y2 + h2));
        }

        public static double RectDist(int x1, int y1, int w1, int h1, int x2, int y2, int w2, int h2)
        {
            RectGap(x1, y1, w1, h1, x2, y2, w2, h2, out int gx, out int gy);
            return Math.Sqrt((double)gx * gx + (double)gy * gy);
        }

        public static bool SharedEdge(int x1, int y1, int w1, int h1, int x2, int y2, int w2, int h2)
        {
            RectGap(x1, y1, w1, h1, x2, y2, w2, h2, out int gx, out int gy);
            if (gx == 0 && gy == 0)
            {
                int ox = Math.Min(x1 + w1, x2 + w2) - Math.Max(x1, x2);
                int oy = Math.Min(y1 + h1, y2 + h2) - Math.Max(y1, y2);
                return (ox > 0 && oy >= 0) || (oy > 0 && ox >= 0);
            }
            return false;
        }

        // ---------- can_place ----------
        public static void Footprint(ER3BuildingDef d, int rot, out int w, out int h)
        {
            if (d != null && d.swap_footprint && (rot & 1) == 1) { w = d.h; h = d.w; }
            else { w = d != null ? d.w : 1; h = d != null ? d.h : 1; }
        }

        public bool CanPlace(string bid, int x, int y, int ignore_uid = -1, int rot = 0)
        {
            var d = config.byId[bid];
            Footprint(d, rot, out int bw, out int bh);
            if (x < 0 || y < 0 || x + bw > w || y + bh > h) return false;
            if (d.limit > 0)
            {
                int n = 0;
                foreach (var b in buildings) if (b.bid == bid && b.uid != ignore_uid) n++;
                if (n >= d.limit) return false;
            }
            if (bid != "fountain" && FountainZone.HitsPlaza(x, y, bw, bh)) return false;
            int water_n = 0, land_n = 0, shallow_n = 0;
            for (int yy = y; yy < y + bh; yy++)
            {
                int bas = yy * w;
                for (int xx = x; xx < x + bw; xx++)
                {
                    int i = bas + xx;
                    int u = occ[i];
                    if (u >= 0 && u != ignore_uid) return false;
                    byte c = cells[i];
                    if (c == ER3Map.ROCK) return false;
                    if (bid == "fishery")
                    {
                        if (c == ER3Map.SEA) water_n++;
                        else if (c == ER3Map.SHALLOW) { shallow_n++; water_n++; }
                        else land_n++;
                    }
                    else if (bid == "road") { if (c != ER3Map.LAND) return false; }
                    else if (d.shallow_ok) { if (c == ER3Map.SEA) return false; }
                    else { if (c != ER3Map.LAND) return false; }
                }
            }
            if (bid == "fishery")
            {
                if (water_n == 0 || (land_n == 0 && shallow_n == 0)) return false;
            }
            return true;
        }

        // ---------- place / demolish / move / crop / road ----------
        public ER3Building Place(string bid, int x, int y, bool free = false, string crop = null,
            bool quiet = false, bool active = false, bool is_true = false, int rot = 0)
        {
            var d = config.byId[bid];
            if (is_true && !TrueAllowed(bid)) return null;
            if (d.gift && !free) return null;
            if (!free && !Unlocked(bid)) return null;
            rot &= 1;
            if (!CanPlace(bid, x, y, -1, rot)) return null;
            double cost = free ? 0.0 : UnitCost(bid, is_true).Value;
            if (!free && funds + EPS < cost) return null;
            int uid = next_uid++;
            bool is_road = d.cat == "road";
            int state;
            double finish;
            if (is_road || active || free)
            {
                state = 1;
                if (is_road || active) finish = t;
                else
                {
                    double bt = d.fast_build ? rules.stall_build_time : rules.build_time;
                    finish = t + bt;
                }
            }
            else
            {
                state = 0;
                double bt = d.fast_build ? rules.stall_build_time : rules.build_time;
                finish = t + bt;
            }
            if (bid == "farm" && crop == null) crop = string.IsNullOrEmpty(d.crop) ? "wheat" : d.crop;
            Footprint(d, rot, out int fw, out int fh);
            bool manualStaged = manual && state == 0 && !is_road && (d.cat == "residence" || d.cat == "commerce");
            var b = new ER3Building
            {
                uid = uid, bid = bid, d = d, x = x, y = y, w = fw, h = fh, rot = rot,
                state = state, finish_at = finish, paid = cost, crop = crop,
                is_gift = free, is_true = is_true, is_road = is_road,
            };
            if (manualStaged)
            {
                b.build_stages = ManualRules.StagesFor(bid, fw * fh);
                b.build_stage = 0;
                b.stage_until = t;
            }
            buildings.Add(b);
            by_uid[uid] = b;
            SetCells(b, uid);
            if (is_road) RegisterRoad(b, uid);
            if (!free)
            {
                funds -= cost;
                DsAdd("spend", cost);
                DsMapAdd("spend_by_type", bid, cost);
                flow[is_true ? "spend_true" : "spend_normal"] += cost;
                if (is_true)
                {
                    true_spend += cost;
                    bought_true.TryGetValue(bid, out int bt1); bought_true[bid] = bt1 + 1;
                    DsMapInc("bought_true", bid);
                }
                else
                {
                    normal_spend += cost;
                    bought_normal.TryGetValue(bid, out int bn1); bought_normal[bid] = bn1 + 1;
                    DsMapInc("bought_normal", bid);
                }
                if (d.cat == "residence" || d.cat == "commerce")
                {
                    if (is_true) true_res_shop_bought++; else normal_res_shop_bought++;
                }
                LedgerAdd(is_road ? "road" : "build", -(double)cost, 0, bid + (is_true ? "_true" : ""));
            }
            if (!quiet) { actions++; DsInc("actions"); }
            if (!free)
            {
                built_days.Add(bid);
                if (!first_build_day.ContainsKey(bid)) first_build_day[bid] = day;
                if (is_true)
                {
                    true_built_days.Add(bid);
                    if (!true_first_day.ContainsKey(bid)) true_first_day[bid] = day;
                }
            }
            if (state == 0 && !is_road && !manualStaged) PushPending(finish, uid);
            if (state == 1 && !is_road) OnBuildingCompleted(b);
            if (is_road || bid == "fountain") BumpRoadVersion();
            dirty = true;
            if (is_road || d.cat == "residence" || d.cat == "commerce" || bid == "lookout") dirty_routes = true;
            if (!quiet) UpdateProgression();
            return b;
        }

        // Mirrors Python heapq tuple ordering (finish, uid); the reference engine removes due entries by
        // slicing pending[1:] without re-heapifying, which can reorder a 3+ entry heap, so the same
        // push-only heap layout is kept for tick-exact parity with r2_rec.
        static int PendingCmp(KeyValuePair<double, int> a, KeyValuePair<double, int> b)
        {
            int c = a.Key.CompareTo(b.Key);
            return c != 0 ? c : a.Value.CompareTo(b.Value);
        }

        void PendingSiftDown(int startpos, int pos)
        {
            var newitem = pending[pos];
            while (pos > startpos)
            {
                int parentpos = (pos - 1) >> 1;
                var parent = pending[parentpos];
                if (PendingCmp(newitem, parent) < 0)
                {
                    pending[pos] = parent;
                    pos = parentpos;
                    continue;
                }
                break;
            }
            pending[pos] = newitem;
        }

        void PendingSiftUp(int pos)
        {
            int endpos = pending.Count;
            int startpos = pos;
            var newitem = pending[pos];
            int childpos = 2 * pos + 1;
            while (childpos < endpos)
            {
                int rightpos = childpos + 1;
                if (rightpos < endpos && !(PendingCmp(pending[childpos], pending[rightpos]) < 0))
                    childpos = rightpos;
                pending[pos] = pending[childpos];
                pos = childpos;
                childpos = 2 * pos + 1;
            }
            pending[pos] = newitem;
            PendingSiftDown(startpos, pos);
        }

        void PushPending(double finish, int uid)
        {
            pending.Add(new KeyValuePair<double, int>(finish, uid));
            PendingSiftDown(0, pending.Count - 1);
        }

        public void HeapifyPending()
        {
            for (int i = pending.Count / 2 - 1; i >= 0; i--) PendingSiftUp(i);
        }

        void SetCells(ER3Building b, int uid)
        {
            if (b.bid == "fountain") { FountainZone.SetEngineOcc(occ, w, b.x, b.y, b.w, b.h, uid); return; }
            for (int yy = b.y; yy < b.y + b.h; yy++)
            {
                int bas = yy * w;
                for (int xx = b.x; xx < b.x + b.w; xx++) occ[bas + xx] = uid;
            }
        }

        void ClearCells(ER3Building b)
        {
            if (b.bid == "fountain") { FountainZone.ClearEngineOcc(occ, w, b.x, b.y, b.w, b.h, b.uid); return; }
            for (int yy = b.y; yy < b.y + b.h; yy++)
            {
                int bas = yy * w;
                for (int xx = b.x; xx < b.x + b.w; xx++) occ[bas + xx] = -1;
            }
        }

        void RegisterRoad(ER3Building b, int uid)
        {
            b.road_cells = new List<int>();
            for (int yy = b.y; yy < b.y + b.h; yy++)
            {
                int bas = yy * w;
                for (int xx = b.x; xx < b.x + b.w; xx++)
                {
                    int i = bas + xx;
                    road_at[i] = uid;
                    b.road_cells.Add(i);
                }
            }
        }

        void UnregisterRoad(ER3Building b)
        {
            if (b.road_cells != null) foreach (int i in b.road_cells) road_at[i] = -1;
            b.road_cells = null;
        }

        public double Demolish(int uid, bool quiet = false)
        {
            if (!by_uid.TryGetValue(uid, out var b) || b.is_gift) return 0.0;
            double refund;
            if (b.is_road)
            {
                refund = b.paid * rules.road_refund;
                UnregisterRoad(b);
            }
            else refund = b.paid * rules.refund;
            if (manual && b.state == 1 && (b.d.cat == "commerce" || b.d.cat == "residence"))
            {
                if (b.d.cat == "commerce" && b.shop_phase == 1 && b.lot_goods > EPS)
                {
                    stock += b.lot_goods;
                    b.lot_goods = 0.0;
                }
                if (b.pending_income > EPS)
                {
                    double pi = b.pending_income;
                    b.pending_income = 0.0;
                    CreateIncomeDrop(b, pi);
                }
            }
            ClearCells(b);
            buildings.Remove(b);
            by_uid.Remove(uid);
            if (b == fountain) fountain = null;
            funds += refund;
            flow["refund"] += refund;
            DsAdd("refund", refund);
            EventCount("demolish");
            if (b.paid > 0) LedgerAdd("refund", refund, 0, b.bid);
            if (!quiet) { actions++; DsInc("actions"); }
            if (b.is_road || b.bid == "fountain") BumpRoadVersion();
            dirty = true;
            if (b.is_road || b == fountain || b.d.cat == "residence" || b.d.cat == "commerce" || b.bid == "lookout") dirty_routes = true;
            UpdateProgression();
            return refund;
        }

        public bool Move(int uid, int x, int y, bool quiet = false, int rot = -1)
        {
            if (!by_uid.TryGetValue(uid, out var b) || b.is_gift) return false;
            int newRot = rot >= 0 ? (rot & 1) : b.rot;
            Footprint(b.d, newRot, out int nw, out int nh);
            if (b.x == x && b.y == y && b.rot == newRot && b.w == nw && b.h == nh) return false;
            if (!CanPlace(b.bid, x, y, uid, newRot)) return false;
            double fee = R12 ? MoveFeeFor(b) : 0.0;
            if (fee > 0 && funds + EPS < fee) return false;
            if (b.is_road) UnregisterRoad(b);
            ClearCells(b);
            b.x = x; b.y = y; b.rot = newRot; b.w = nw; b.h = nh;
            SetCells(b, uid);
            if (b.is_road) RegisterRoad(b, uid);
            else if (b.d.cat == "commerce")
            {
                if (b.d.move_no_downtime) b.down_until = -1.0;
                else b.down_until = Math.Max(b.down_until, t + rules.move_downtime);
            }
            b.moved_at = t;
            EventCount("move");
            if (R12)
            {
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
            }
            if (!quiet) { actions++; DsInc("actions"); }
            if (b.is_road || b.bid == "fountain") BumpRoadVersion();
            dirty = true;
            if (b.is_road || b.d.cat == "residence" || b.d.cat == "commerce" || b.bid == "lookout") dirty_routes = true;
            UpdateProgression();
            return true;
        }

        public bool SetCrop(int uid, string crop, bool quiet = false)
        {
            if (!by_uid.TryGetValue(uid, out var b) || b.bid != "farm" || !config.cropById.ContainsKey(crop)) return false;
            if (manual)
            {
                if (b.crop_phase != 0) return false;
                b.crop = crop;
                EventCount("crop_switch");
                dirty = true;
                if (!quiet) { actions++; DsInc("actions"); }
                return true;
            }
            if (b.crop == crop && b.next_yield != null) return false;
            double clock_rate = 1.0;
            if (b.b.cycle != 0.0 && b.crop != null && config.cropById.ContainsKey(b.crop))
                clock_rate = config.cropById[b.crop].cycle / b.b.cycle;
            b.crop = crop;
            if (b.state == 1) b.next_yield = t + config.cropById[crop].cycle / clock_rate;
            else b.next_yield = null;
            EventCount("crop_switch");
            dirty = true;
            if (!quiet) { actions++; DsInc("actions"); }
            return true;
        }

        public int BuildRoadPath(IList<int[]> pts, bool quiet = false)
        {
            int n = 0;
            double rc = UnitCost("road").Value;
            foreach (var p in pts)
            {
                if (funds + EPS < rc) break;
                if (Place("road", p[0], p[1], quiet: true) != null) n++;
                else break;
            }
            if (n > 0 && !quiet) { actions++; DsInc("actions"); }
            return n;
        }

        void ScheduleRestock(double now)
        {
            foreach (var b in active_shop)
            {
                if (b.stocked_out)
                {
                    b.restock_at = b.d.restock_no_wait ? -1.0 : now + rules.restock_wait;
                    b.stocked_out = false;
                    restock_events++;
                    EventCount("restock");
                }
            }
        }

        bool IsAdj(ER3Building b, ER3Building s)
        {
            if (rules.adjacent_shared_edge) return SharedEdge(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h);
            return RectDist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h) <= s.d.radius + EPS;
        }

        // ---------- roads ----------
        void ComputeRoads()
        {
            int W = w, H = h;
            var root = new bool[W * H];
            if (!rules.require_fountain_root)
            {
                for (int i = 0; i < road_at.Length; i++) if (road_at[i] >= 0) root[i] = true;
            }
            else if (fountain != null)
            {
                var q = new Queue<int>();
                for (int i = 0; i < road_at.Length; i++)
                {
                    if (road_at[i] < 0) continue;
                    int x = i % W, y = i / W;
                    if (FountainZone.IsPlazaCell(x, y) || FountainZone.IsAdjacentToPlaza(x, y))
                    {
                        root[i] = true;
                        q.Enqueue(i);
                    }
                }
                while (q.Count > 0)
                {
                    int i = q.Dequeue();
                    int x = i % W, y = i / W;
                    if (x > 0 && road_at[i - 1] >= 0 && !root[i - 1]) { root[i - 1] = true; q.Enqueue(i - 1); }
                    if (x + 1 < W && road_at[i + 1] >= 0 && !root[i + 1]) { root[i + 1] = true; q.Enqueue(i + 1); }
                    if (y > 0 && road_at[i - W] >= 0 && !root[i - W]) { root[i - W] = true; q.Enqueue(i - W); }
                    if (y + 1 < H && road_at[i + W] >= 0 && !root[i + W]) { root[i + W] = true; q.Enqueue(i + W); }
                }
            }
            inRoot = root;
            var adj_all = new Dictionary<int, List<int>>();
            foreach (var b in buildings)
            {
                if (b.is_road)
                {
                    bool acc = false;
                    if (b.road_cells != null) foreach (int i in b.road_cells) if (root[i]) { acc = true; break; }
                    b.accessible = acc;
                    continue;
                }
                var adj = new List<int>();
                int x0 = b.x, y0 = b.y, x1 = b.x + b.w - 1, y1 = b.y + b.h - 1;
                if (x0 - 1 >= 0)
                    for (int yy = y0; yy <= y1; yy++)
                    {
                        int i = yy * W + x0 - 1;
                        if (road_at[i] >= 0 && root[i]) adj.Add(i);
                    }
                if (x1 + 1 < W)
                    for (int yy = y0; yy <= y1; yy++)
                    {
                        int i = yy * W + x1 + 1;
                        if (road_at[i] >= 0 && root[i]) adj.Add(i);
                    }
                if (y0 - 1 >= 0)
                {
                    int bas = (y0 - 1) * W;
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        int i = bas + xx;
                        if (road_at[i] >= 0 && root[i]) adj.Add(i);
                    }
                }
                if (y1 + 1 < H)
                {
                    int bas = (y1 + 1) * W;
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        int i = bas + xx;
                        if (road_at[i] >= 0 && root[i]) adj.Add(i);
                    }
                }
                adj_all[b.uid] = adj;
                b.accessible = (b.d.cat == "residence" || b.d.cat == "commerce") ? adj.Count > 0 : true;
            }
            adj_road = adj_all;
        }

        public bool RoadRootAt(int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return false;
            int i = y * w + x;
            return road_at[i] >= 0 && inRoot != null && inRoot[i];
        }

        bool RoadAdjLive(ER3Building b)
        {
            int W = w;
            int x0 = b.x, y0 = b.y, x1 = b.x + b.w - 1, y1 = b.y + b.h - 1;
            for (int xx = x0; xx <= x1; xx++)
            {
                if (y0 - 1 >= 0)
                {
                    int i = (y0 - 1) * W + xx;
                    if (road_at[i] >= 0 && inRoot[i]) return true;
                }
                if (y1 + 1 < h)
                {
                    int i = (y1 + 1) * W + xx;
                    if (road_at[i] >= 0 && inRoot[i]) return true;
                }
            }
            for (int yy = y0; yy <= y1; yy++)
            {
                if (x0 - 1 >= 0)
                {
                    int i = yy * W + x0 - 1;
                    if (road_at[i] >= 0 && inRoot[i]) return true;
                }
                if (x1 + 1 < W)
                {
                    int i = yy * W + x1 + 1;
                    if (road_at[i] >= 0 && inRoot[i]) return true;
                }
            }
            return false;
        }

        // ---------- routes ----------
        void ComputeRoutes()
        {
            var newRoutes = new Dictionary<int, List<int[]>>();
            var shops = new List<ER3Building>();
            foreach (var b in active_shop)
                if (b.accessible && adj_road.TryGetValue(b.uid, out var ar) && ar.Count > 0) shops.Add(b);
            if (shops.Count > 0)
            {
                int W = w, H = h;
                bool walkPlaza = rules.require_fountain_root && fountain != null;
                var shop_maps = new List<(int uid, double sdist, int[] dist)>();
                int n = W * H;
                foreach (var s in shops)
                {
                    double sdist = s.b.dist;
                    int limit = (int)Math.Ceiling(sdist) + 1;
                    var dist = new int[n];
                    for (int k = 0; k < n; k++) dist[k] = INF;
                    var buckets = new List<int>[limit + 2];
                    for (int k = 0; k < buckets.Length; k++) buckets[k] = new List<int>();
                    foreach (int i in adj_road[s.uid])
                    {
                        if (dist[i] == INF) { dist[i] = 0; buckets[0].Add(i); }
                    }
                    for (int di = 0; di <= limit; di++)
                    {
                        var bl = buckets[di];
                        while (bl.Count > 0)
                        {
                            int i = bl[bl.Count - 1];
                            bl.RemoveAt(bl.Count - 1);
                            if (dist[i] != di) continue;
                            int nd = di + 1;
                            if (nd > limit) continue;
                            int x = i % W, y = i / W;
                            if (x > 0)
                            {
                                int j = i - 1;
                                if ((inRoot[j] || (walkPlaza && FountainZone.IsPlazaCell(x - 1, y))) && nd < dist[j]) { dist[j] = nd; buckets[nd].Add(j); }
                            }
                            if (x + 1 < W)
                            {
                                int j = i + 1;
                                if ((inRoot[j] || (walkPlaza && FountainZone.IsPlazaCell(x + 1, y))) && nd < dist[j]) { dist[j] = nd; buckets[nd].Add(j); }
                            }
                            if (y > 0)
                            {
                                int j = i - W;
                                if ((inRoot[j] || (walkPlaza && FountainZone.IsPlazaCell(x, y - 1))) && nd < dist[j]) { dist[j] = nd; buckets[nd].Add(j); }
                            }
                            if (y + 1 < H)
                            {
                                int j = i + W;
                                if ((inRoot[j] || (walkPlaza && FountainZone.IsPlazaCell(x, y + 1))) && nd < dist[j]) { dist[j] = nd; buckets[nd].Add(j); }
                            }
                        }
                    }
                    shop_maps.Add((s.uid, sdist, dist));
                }
                foreach (var r in active_res)
                {
                    if (!r.accessible) continue;
                    if (!adj_road.TryGetValue(r.uid, out var radj) || radj.Count == 0) continue;
                    var lst = new List<int[]>();
                    foreach (var sm in shop_maps)
                    {
                        int best = -1;
                        foreach (int i in radj)
                        {
                            int v = sm.dist[i];
                            if (v < INF && v + 1 <= sm.sdist + EPS && (best < 0 || v < best)) best = v;
                        }
                        if (best >= 0) lst.Add(new[] { best + 1, sm.uid });
                    }
                    lst.Sort((a, c) => a[0] != c[0] ? a[0].CompareTo(c[0]) : a[1].CompareTo(c[1]));
                    if (lst.Count > 0) newRoutes[r.uid] = lst;
                }
            }
            routes = newRoutes;
        }

        public void Recompute()
        {
            RecomputeCount++;
            bool pt = PreviewTimingEnabled && PtPhasesOn;
            long t0 = pt ? PtNow() : 0, t1;
            // R12.1: road adjacency feeds combos and public auras for every category, so any layout change recomputes it.
            if (R12) dirty_routes = true;
            if (dirty_routes)
            {
                ComputeRoads();
                if (pt) { t1 = PtNow(); PtRoadsMs += PtMs(t0, t1); t0 = t1; }
                R12Prepass();
                if (pt) { t1 = PtNow(); PtCombosMs += PtMs(t0, t1); t0 = t1; }
                ComputeBuffs();
                if (pt) { t1 = PtNow(); PtBuffsMs += PtMs(t0, t1); t0 = t1; }
                if (R12)
                {
                    RecomputePublicR12();
                    if (pt) { t1 = PtNow(); PtPublicMs += PtMs(t0, t1); t0 = t1; }
                    ApplyComboRewards();
                    if (pt) { t1 = PtNow(); PtRewardsMs += PtMs(t0, t1); t0 = t1; }
                    ComputeRoutesR12();
                    if (pt) { t1 = PtNow(); PtRoutesMs += PtMs(t0, t1); t0 = t1; }
                }
                else ComputeRoutes();
                dirty_routes = false;
            }
            else
            {
                R12Prepass();
                if (pt) { t1 = PtNow(); PtCombosMs += PtMs(t0, t1); t0 = t1; }
                ComputeBuffs();
                if (pt) { t1 = PtNow(); PtBuffsMs += PtMs(t0, t1); t0 = t1; }
                if (R12)
                {
                    RecomputePublicR12();
                    if (pt) { t1 = PtNow(); PtPublicMs += PtMs(t0, t1); t0 = t1; }
                    ApplyComboRewards();
                    if (pt) { t1 = PtNow(); PtRewardsMs += PtMs(t0, t1); t0 = t1; }
                }
            }
            dirty = false;
        }

        public void EnsureComputed()
        {
            if (dirty) Recompute();
        }

        // ---------- tick ----------
        public void Tick()
        {
            int t0 = t;
            double day_sec = (int)rules.day_seconds;
            double local = t0 - (day - 1) * day_sec;
            double dt = 1.0;
            // construction completion (follows reference engine: only pending[0], slice removal without re-heapify)
            while (pending.Count > 0 && pending[0].Key <= t0 + EPS)
            {
                var e = pending[0];
                by_uid.TryGetValue(e.Value, out var b);
                if (b == null || b.state != 0 || Math.Abs(b.finish_at - e.Key) > EPS)
                {
                    pending.RemoveAt(0);
                    continue;
                }
                if (e.Key > t0 + EPS) break;
                pending.RemoveAt(0);
                b.state = 1;
                if (b.d.cat == "production") b.next_yield = null;
                OnBuildingCompleted(b);
                dirty = true;
                if (b.d.cat == "residence" || b.d.cat == "commerce" || b.bid == "lookout") dirty_routes = true;
                LogEvent("built", new Dictionary<string, object> { ["bid"] = b.bid, ["uid"] = e.Value });
            }
            if (dirty) Recompute();
            int actions_before = actions;
            bool night = rules.night_seconds > 0 && local >= day_sec - rules.night_seconds;
            double f_funds = funds, f_stock = stock, f_cap = cap;
            var ds = day_stats;
            var fl = flow;
            var res_list = active_res;
            var shops = active_shop;
            var prod_list = active_prod;

            // 1) production + harbor goods
            double prev_stock = f_stock;
            foreach (var b in prod_list)
            {
                if (manual && b.bid == "farm") continue;
                if (b.next_yield == null) continue;
                double ny = b.next_yield.Value;
                double yld = b.b.yield, cyc = b.b.cycle;
                int guard = 0;
                while (ny <= t0 + dt - 1e-9 && guard < 4)
                {
                    if (manual)
                    {
                        // 预留待领货物容量，超额留源头
                        double room = f_cap - PendingAmount("goods") - f_stock;
                        if (yld > room + EPS) break;
                    }
                    f_stock += yld;
                    fl["goods_in"] += yld;
                    DsAdd("prod", yld);
                    DsMapAdd("prod_by_type", b.bid, yld);
                    ny += cyc;
                    guard++;
                }
                b.next_yield = ny;
            }
            double harbor = 0.0;
            foreach (var b in res_list)
            {
                double g = b.b.goods_ps;
                if (g > 0.0) harbor += g * dt;
            }
            if (manual && harbor > 0.0)
            {
                double room = f_cap - PendingAmount("goods") - f_stock;
                harbor = room > EPS ? Math.Min(harbor, room) : 0.0;
            }
            if (harbor > 0.0)
            {
                f_stock += harbor;
                fl["goods_harbor"] += harbor;
                DsAdd("harbor_goods", harbor);
            }
            if (f_stock > f_cap)
            {
                double wst = f_stock - f_cap;
                f_stock = f_cap;
                fl["goods_waste"] += wst;
                DsAdd("waste", wst);
                waste_events++;
                last_waste_t = t0;
                EventCount("waste_tick");
            }
            if (!manual && prev_stock <= EPS && f_stock > EPS) ScheduleRestock(t0);

            // 2) life consumption
            double total_need = 0.0;
            foreach (var b in res_list)
            {
                double lp = b.b.life_ps;
                if (lp > 0.0) total_need += lp * dt;
            }
            bool shortage_now = false;
            if (total_need > 0.0)
            {
                double avail = f_stock < total_need ? f_stock : total_need;
                double frac = avail / total_need;
                f_stock -= avail;
                fl["goods_life"] += avail;
                DsAdd("life", avail);
                double shortAmt = total_need - avail;
                if (shortAmt > EPS)
                {
                    fl["life_short"] += shortAmt;
                    DsAdd("life_short", shortAmt);
                    shortage_now = true;
                }
                foreach (var b in res_list)
                {
                    double lp = b.b.life_ps;
                    if (lp <= 0.0) continue;
                    if (frac >= 1.0 - 1e-9)
                    {
                        if (b.shortage_active)
                        {
                            b.shortage_active = false;
                            LogEvent("shortage_end", new Dictionary<string, object> { ["uid"] = b.uid, ["bid"] = b.bid });
                        }
                        b.shortage_t = 0.0;
                    }
                    else
                    {
                        b.shortage_t += dt;
                        if (b.shortage_t > max_shortage_streak) max_shortage_streak = b.shortage_t;
                        if (!b.shortage_active && b.shortage_t > rules.shortage_seconds + EPS)
                        {
                            b.shortage_active = true;
                            shortage_events++;
                            DsInc("shortage_events");
                            LogEvent("shortage_start", new Dictionary<string, object> { ["uid"] = b.uid, ["bid"] = b.bid });
                        }
                    }
                }
            }
            if (shortage_now) DsAdd("shortage_seconds", dt);

            // 3) shopping
            var rem = new double[shops.Count];
            var shop_index = new Dictionary<int, int>();
            for (int i = 0; i < shops.Count; i++)
            {
                var b = shops[i];
                bool ok = b.accessible && t0 >= b.down_until && t0 >= b.restock_at;
                if (ok)
                {
                    double sps = b.b.sales_ps;
                    if (night) sps *= b.b.night_mult;
                    rem[i] = sps * dt;
                }
                else rem[i] = 0.0;
                shop_index[b.uid] = i;
            }
            double refund_goods = 0.0;
            var stockout_uids = new HashSet<int>();
            double sold_tick = 0.0;
            if (R12)
            {
                sold_tick = TickShoppingR12(res_list, shops, night, dt, ref f_stock, ref f_funds, ref refund_goods, stockout_uids, ds, fl);
            }
            else if (!manual)
            {
            foreach (var r in res_list)
            {
                double dem = r.b.demand_ps * dt;
                if (dem <= 0.0) continue;
                routes.TryGetValue(r.uid, out var rl);
                if (rl != null && rl.Count > 0)
                {
                    foreach (var item in rl)
                    {
                        if (dem <= 1e-12) break;
                        int suid = item[1];
                        if (!shop_index.TryGetValue(suid, out int idx)) continue;
                        double c = rem[idx];
                        if (c <= 1e-12) continue;
                        if (f_stock <= EPS) { stockout_uids.Add(suid); continue; }
                        var shop = shops[idx];
                        double amt = dem;
                        if (c < amt) amt = c;
                        if (f_stock < amt) amt = f_stock;
                        if (amt <= 1e-12) continue;
                        f_stock -= amt;
                        rem[idx] = c - amt;
                        dem -= amt;
                        double rev = amt * shop.b.price;
                        f_funds += rev;
                        shop.income_total += rev;
                        shop.day_income += rev;
                        fl["income_shop"] += rev;
                        fl["goods_sold"] += amt;
                        DsAdd("gross_shop", rev);
                        DsAdd("sold", amt);
                        DsMapAdd("sold_by_type", shop.bid, amt);
                        DsMapAdd("income_by_type", shop.bid, rev);
                        sold_tick += amt;
                        if (shop.b.refund)
                        {
                            double per = shop.d.bakery_refund_per > 0 ? shop.d.bakery_refund_per : 5.0;
                            refund_goods += amt / per;
                            EventCount("bakery_refund_tick");
                        }
                    }
                }
                if (dem > 1e-12)
                {
                    fl["demand_unsold"] += dem;
                    DsAdd("unsold", dem);
                }
            }
            }
            foreach (int suid in stockout_uids)
            {
                var shop = shops[shop_index[suid]];
                if (!shop.stocked_out)
                {
                    shop.stocked_out = true;
                    stockout_events++;
                    EventCount("stockout");
                }
            }
            if (refund_goods > 0.0)
            {
                double prev2 = f_stock;
                f_stock += refund_goods;
                fl["goods_refund"] += refund_goods;
                DsAdd("bakery_refund", refund_goods);
                if (f_stock > f_cap)
                {
                    double wst = f_stock - f_cap;
                    f_stock = f_cap;
                    fl["goods_waste"] += wst;
                    DsAdd("waste", wst);
                    waste_events++;
                    last_waste_t = t0;
                    EventCount("waste_tick");
                }
                if (!manual && prev2 <= EPS && f_stock > EPS) ScheduleRestock(t0);
            }
            if (manual)
            {
                // 售罄再收款：余货不随旧营业窗口报废
                foreach (var b in shops)
                {
                    if (b.shop_phase == 1 && b.lot_goods <= EPS) b.shop_phase = 2;
                }
            }
            if (sold_tick > 0.0 && ledger != null) LedgerAdd("sales", 0.0, -sold_tick, "tick");

            // 4) residential income
            if (!manual)
            {
            foreach (var b in res_list)
            {
                double inc = b.b.income_ps * dt;
                if (inc <= 0.0) continue;
                if (b.shortage_active)
                {
                    double pen = b.d.shortage_penalty > 0 ? b.d.shortage_penalty : rules.shortage_income_mult;
                    inc *= 1.0 - pen;
                    EventCount("shortage_penalty_tick");
                }
                f_funds += inc;
                b.income_total += inc;
                b.day_income += inc;
                fl["income_res"] += inc;
                DsAdd("gross_res", inc);
                DsMapAdd("income_by_type", b.bid, inc);
            }
            }
            else
            {
                ManualTickResidence(res_list, t0, dt);
                foreach (var b in prod_list)
                    if (b.bid == "farm" && b.crop_phase == 1 && t0 + EPS >= b.ripe_at) b.crop_phase = 2;
            }
            funds = f_funds;
            stock = f_stock;
            if (manual) RefreshPendingBuildings();
            bool acted_now = actions != actions_before;
            bool cd_left = t0 - acted_at < rules.order_interval - EPS;
            if (acted_now) DsInc("active_ticks");
            else if (cd_left) { cooldown_ticks++; DsInc("cooldown_ticks"); }
            else
            {
                if (last_status == "saving") { saving_ticks++; DsInc("saving_ticks"); }
                else if (last_status == "observing") { observing_ticks++; DsInc("observing_ticks"); }
                else if (last_status == "idle") { idle_ticks++; DsInc("idle_ticks"); }
                else if (last_status == "broke" || funds + EPS < min_entry)
                {
                    wait_broke += dt; DsAdd("wait_broke", dt); DsInc("wait_ticks");
                }
                else
                {
                    wait_can_buy += dt; DsAdd("wait_can_buy", dt); DsInc("wait_ticks");
                }
            }
            if (tick_log_enabled)
            {
                if (tick_log == null) tick_log = new List<double[]>();
                tick_log.Add(new double[]
                {
                    t0, Math.Round(funds, 3), Math.Round(stock, 3), TotalPop(),
                    Math.Round(Ds("gross_res"), 3), Math.Round(Ds("gross_shop"), 3),
                    Math.Round(Ds("life_short"), 3), Math.Round(Ds("unsold"), 3),
                    buildings.Count,
                });
            }
            UpdateProgression();
            t++;
            if (local == day_sec - 1) FinalizeDay();
        }

        double R(double x, int digits) => Math.Round(x, digits);

        public Dictionary<string, object> FinalizeDay()
        {
            var ds = day_stats;
            int pop = TotalPop();
            int built = buildings.Count;
            int area = TotalArea();
            var available_types = UnlockedTypes();
            if (ledger != null) LedgerAdd("day_close", 0, 0, "day" + day);
            double pendingFunds = PendingAmount("funds");
            double pendingGoods = PendingAmount("goods");
            bool cash_ok = Math.Abs((Ds("start_funds") + Ds("gross_res") + Ds("gross_shop") + Ds("refund") - Ds("spend")) - (funds + pendingFunds)) < 1e-5;
            double shopLots = 0.0;
            if (manual)
                foreach (var b in buildings)
                    if (b.d.cat == "commerce" && b.shop_phase == 1) shopLots += b.lot_goods;
            bool goods_ok = Math.Abs((Ds("start_stock") + Ds("prod") + Ds("harbor_goods") + Ds("bakery_refund") - Ds("life") - Ds("sold") - Ds("waste")) - (stock + shopLots + pendingGoods)) < 1e-5;
            if (!(cash_ok && goods_ok))
                throw new ER3Exception("conservation fail day " + day + ": cash=" + cash_ok + " goods=" + goods_ok + " funds=" + funds + " stock=" + stock);
            foreach (var b in buildings)
            {
                if (b.state != 1) continue;
                foreach (var ef in b.effects)
                {
                    trigger_effect_days.TryGetValue(ef, out int c);
                    trigger_effect_days[ef] = c + 1;
                }
                if (b.shortage_active) { trigger_effect_days.TryGetValue("shortage_penalty_active", out int c); trigger_effect_days["shortage_penalty_active"] = c + 1; }
                if (b.is_true) { trigger_effect_days.TryGetValue("true_building_active", out int c); trigger_effect_days["true_building_active"] = c + 1; }
            }
            var counts = new Dictionary<string, int>();
            foreach (var b in buildings)
            {
                counts.TryGetValue(b.bid, out int c);
                counts[b.bid] = c + 1;
            }
            int count_true = 0;
            foreach (var b in buildings) if (b.is_true) count_true++;
            var built_types_now = new HashSet<string>(first_build_day.Keys) { "fountain" };
            var row = new Dictionary<string, object>
            {
                ["day"] = day,
                ["funds"] = R(funds, 4),
                ["gross_income"] = R(Ds("gross_res") + Ds("gross_shop"), 4),
                ["gross_res"] = R(Ds("gross_res"), 4),
                ["gross_shop"] = R(Ds("gross_shop"), 4),
                ["spend"] = R(Ds("spend"), 4),
                ["refund"] = R(Ds("refund"), 4),
                ["net_cash"] = R(funds - Ds("start_funds"), 4),
                ["pop"] = pop,
                ["stock"] = R(stock, 4),
                ["cap"] = R(cap, 2),
                ["prod"] = R(Ds("prod"), 4),
                ["harbor_goods"] = R(Ds("harbor_goods"), 4),
                ["bakery_refund"] = R(Ds("bakery_refund"), 4),
                ["life"] = R(Ds("life"), 4),
                ["sold"] = R(Ds("sold"), 4),
                ["waste"] = R(Ds("waste"), 4),
                ["life_short"] = R(Ds("life_short"), 4),
                ["unsold"] = R(Ds("unsold"), 4),
                ["shortage_seconds"] = R(Ds("shortage_seconds"), 3),
                ["shortage_events"] = DsInt("shortage_events"),
                ["building_count"] = built,
                ["true_building_count"] = count_true,
                ["area"] = area,
                ["actions"] = DsInt("actions"),
                ["failed_actions"] = DsInt("failed_actions"),
                ["wait_can_buy"] = R(Ds("wait_can_buy"), 3),
                ["wait_broke"] = R(Ds("wait_broke"), 3),
                ["saving_ticks"] = DsInt("saving_ticks"),
                ["idle_ticks"] = DsInt("idle_ticks"),
                ["cooldown_ticks"] = DsInt("cooldown_ticks"),
                ["observing_ticks"] = DsInt("observing_ticks"),
                ["available_types_count"] = available_types.Count,
                ["available_types"] = available_types,
                ["built_types_count"] = built_types_now.Count,
                ["bought_normal"] = new Dictionary<string, int>((Dictionary<string, int>)ds["bought_normal"]),
                ["bought_true"] = new Dictionary<string, int>((Dictionary<string, int>)ds["bought_true"]),
                ["counts"] = counts,
                ["income_by_type"] = RoundMap((Dictionary<string, double>)ds["income_by_type"], 3),
                ["sold_by_type"] = RoundMap((Dictionary<string, double>)ds["sold_by_type"], 3),
                ["prod_by_type"] = RoundMap((Dictionary<string, double>)ds["prod_by_type"], 3),
                ["spend_by_type"] = RoundMap((Dictionary<string, double>)ds["spend_by_type"], 3),
                ["softlock"] = DiagnoseSoftlock(),
                ["income_per_min"] = R((Ds("gross_res") + Ds("gross_shop")) / (rules.day_seconds / 60.0), 3),
            };
            if (Prog != null || manual)
            {
                row["xp"] = xp; row["level"] = Level;
                row["pending_funds"] = R(pendingFunds, 4); row["pending_goods"] = R(pendingGoods, 4);
                row["pending_drops"] = pending_drops.Count;
            }
            if (snapshot_days)
                row["snapshot"] = new Dictionary<string, object>
                {
                    ["t"] = t, ["day"] = day, ["funds"] = R(funds, 2), ["stock"] = R(stock, 2),
                    ["pop"] = TotalPop(),
                    ["buildings"] = BuildingTuples(),
                };
            daily.Add(row);
            foreach (var b in buildings)
            {
                if (b.state == 1 && !b.is_gift)
                {
                    built_days.Add(b.bid);
                    if (!first_build_day.ContainsKey(b.bid)) first_build_day[b.bid] = day;
                }
            }
            day++;
            if (day <= rules.days)
            {
                NewDayStats(shopLots + pendingGoods, pendingFunds);
                min_entry = CalcMinEntry();
            }
            if (R12) moves_today = 0;
            return row;
        }

        static Dictionary<string, double> RoundMap(Dictionary<string, double> src, int digits)
        {
            var o = new Dictionary<string, double>();
            foreach (var kv in src) o[kv.Key] = Math.Round(kv.Value, digits);
            return o;
        }

        List<object> BuildingTuples()
        {
            var l = new List<object>();
            foreach (var b in buildings) l.Add(new List<object> { b.bid, b.x, b.y, b.state });
            return l;
        }

        // ---------- run / actions ----------
        public void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++) Tick();
        }

        public bool ApplyAction(Dictionary<string, object> a)
        {
            string op = J.Str(a, "op");
            switch (op)
            {
                case "place":
                {
                    string bid = J.Str(a, "bid");
                    string crop = J.Str(a, "crop", null);
                    bool isTrue = J.Bool(a, "is_true");
                    bool free = J.Bool(a, "free");
                    int rot = J.Int(a, "rot");
                    return Place(bid, J.Int(a, "x"), J.Int(a, "y"), free: free, crop: string.IsNullOrEmpty(crop) ? null : crop, is_true: isTrue, rot: rot) != null;
                }
                case "move":
                    return Move(J.Int(a, "uid"), J.Int(a, "x"), J.Int(a, "y"));
                case "demolish":
                {
                    int du = J.Int(a, "uid");
                    if (!by_uid.ContainsKey(du)) return false;
                    Demolish(du);
                    return true;
                }
                case "set_crop":
                    return SetCrop(J.Int(a, "uid"), J.Str(a, "crop"));
                case "road_path":
                {
                    var pts = new List<int[]>();
                    foreach (var p in J.Arr(a, "points"))
                    {
                        var pair = J.Arr(p);
                        pts.Add(new[] { (int)J.Num(pair[0]), (int)J.Num(pair[1]) });
                    }
                    return BuildRoadPath(pts) > 0;
                }
                default:
                    throw new FormatException("unknown action op: " + op);
            }
        }

        // ---------- manual mode ----------

        Dictionary<string, object> ManualResult(bool ok, string action, string code, string reason, string label,
            double fundsGain = 0.0, double stockDelta = 0.0, bool finished = false)
        {
            return new Dictionary<string, object>
            {
                ["ok"] = ok, ["action"] = action ?? "", ["code"] = code ?? "", ["reason"] = reason ?? "",
                ["label"] = label ?? "", ["funds_gain"] = fundsGain, ["stock_delta"] = stockDelta, ["finished"] = finished,
            };
        }

        string CropNameOf(string id) => config.cropById.TryGetValue(id, out var c) ? c.name : id;

        void ManualActionCount(string action)
        {
            string act = action ?? "";
            stats_actions.TryGetValue(act, out int cur);
            stats_actions[act] = cur + 1;
            string key = act == "advance" ? "clicks_build"
                : act == "plant" ? "plants"
                : act == "harvest" ? "harvests"
                : act == "restock" ? "restocks"
                : act == "collect" ? "collects" : null;
            if (key != null)
            {
                if (!day_stats.ContainsKey(key)) day_stats[key] = 0;
                DsInc(key);
            }
            RefreshPendingBuildings();
        }

        // 真实时钟：0× 时施工动画冷却仍可走完
        public static double wall_clock;

        bool StageReady(ER3Building b)
        {
            return t + EPS >= b.stage_until || (wall_clock > 0.0 && b.stage_wall_until > 0.0 && wall_clock + EPS >= b.stage_wall_until);
        }

        bool ManualCanAct(ER3Building b)
        {
            if (b == null) return false;
            if (b.d.cat == "residence" || b.d.cat == "commerce")
            {
                if (b.state != 1)
                {
                    int stages = b.build_stages > 0 ? b.build_stages : ManualRules.StagesFor(b.bid, b.w * b.h);
                    return b.build_stage < stages && StageReady(b);
                }
                if (b.d.cat == "residence") return b.income_ready;
                if (b.shop_phase == 0) return t + EPS >= b.down_until && stock + EPS >= ManualRules.RestockFor(b.bid);
                return b.shop_phase == 2;
            }
            if (b.bid == "farm" && b.state == 1)
            {
                if (b.crop_phase == 0) return true;
                if (b.crop_phase == 2) return stock + PendingAmount("goods") + b.b.yield <= cap + EPS;
            }
            return false;
        }

        public void RefreshPendingBuildings()
        {
            if (!manual || day_stats == null) return;
            int n = 0;
            foreach (var b in buildings) if (ManualCanAct(b)) n++;
            day_stats["pending_buildings"] = n;
        }

        void ManualTickResidence(List<ER3Building> resList, double t0, double dt)
        {
            var mr = ManualRules;
            double cyc = mr.residence_cycle_sec > 0 ? mr.residence_cycle_sec : 14.0;
            int capUnits = mr.residence_capacity > 0 ? mr.residence_capacity : 3;
            foreach (var b in resList)
            {
                if (b.next_income_at <= 0.0) b.next_income_at = t0 + cyc;
                if (!b.accessible)
                {
                    if (b.next_income_at > t0) b.next_income_at += dt;
                    continue;
                }
                int guard = 0;
                while (b.next_income_at <= t0 + EPS && guard++ < 64)
                {
                    b.next_income_at += cyc;
                    if (b.pending_cycles >= capUnits) continue;
                    double amt = b.b.income_ps * cyc;
                    if (b.shortage_active && amt > 0.0)
                    {
                        double pen = b.d.shortage_penalty > 0 ? b.d.shortage_penalty : rules.shortage_income_mult;
                        amt *= 1.0 - pen;
                        EventCount("shortage_penalty_tick");
                    }
                    b.pending_income += amt;
                    b.pending_cycles++;
                }
                b.income_ready = b.pending_cycles > 0;
            }
        }

        public Dictionary<string, object> AdvanceStage(int uid)
        {
            const string act = "advance";
            if (!manual) return ManualResult(false, act, "manual_off", "自动模式", "自动模式");
            EnsureComputed();
            if (!by_uid.TryGetValue(uid, out var b)) return ManualResult(false, act, "missing", "建筑不存在", "建筑不存在");
            if (b.is_road || b.bid == "fountain" || b.state != 0 || (b.d.cat != "residence" && b.d.cat != "commerce"))
                return ManualResult(false, act, "phase", "phase", "当前不能施工");
            var mr = ManualRules;
            if (b.build_stages <= 0) b.build_stages = mr.StagesFor(b.bid, b.w * b.h);
            if (b.build_stage < 0) b.build_stage = 0;
            if (b.build_stage >= b.build_stages) b.build_stage = b.build_stages - 1;
            if (!StageReady(b))
                return ManualResult(false, act, "busy", "施工中", "施工中");
            b.build_stage++;
            b.stage_until = t + mr.stage_anim_sec;
            b.stage_wall_until = wall_clock + mr.stage_anim_sec;
            bool finished = b.build_stage >= b.build_stages;
            if (finished)
            {
                b.build_stage = b.build_stages;
                b.state = 1;
                b.finish_at = t;
                if (b.d.cat == "residence")
                {
                    b.pending_income = 0.0;
                    b.pending_cycles = 0;
                    b.income_ready = false;
                    b.next_income_at = t + mr.residence_cycle_sec;
                }
                OnBuildingCompleted(b);
                dirty = true;
                dirty_routes = true;
                LogEvent("built", new Dictionary<string, object> { ["bid"] = b.bid, ["uid"] = b.uid });
            }
            ManualActionCount(act);
            UpdateProgression();
            return ManualResult(true, act, "ok", "", "施工 " + b.build_stage + "/" + b.build_stages, 0, 0, finished);
        }

        public Dictionary<string, object> Plant(int uid, string cropId = null)
        {
            const string act = "plant";
            if (!manual) return ManualResult(false, act, "manual_off", "自动模式", "自动模式");
            EnsureComputed();
            if (!by_uid.TryGetValue(uid, out var b)) return ManualResult(false, act, "missing", "建筑不存在", "建筑不存在");
            if (b.bid != "farm") return ManualResult(false, act, "phase", "不是农田", "不是农田");
            if (b.state != 1) return ManualResult(false, act, "phase", "还在施工", "还在施工");
            if (b.crop_phase != 0) return ManualResult(false, act, "phase", "农田正忙", "农田正忙");
            string cid = string.IsNullOrEmpty(cropId) ? b.crop : cropId;
            if (string.IsNullOrEmpty(cid)) cid = config.crops.Count > 0 ? config.crops[0].id : "";
            if (string.IsNullOrEmpty(cid) || !config.cropById.ContainsKey(cid))
                return ManualResult(false, act, "phase", "未知作物", "未知作物");
            b.crop = cid;
            dirty = true;
            EnsureComputed();
            double cyc = b.b.cycle > 0 ? b.b.cycle : config.cropById[cid].cycle;
            b.crop_phase = 1;
            b.ripe_at = t + cyc;
            ManualActionCount(act);
            return ManualResult(true, act, "ok", "", "种植 " + CropNameOf(cid));
        }

        public Dictionary<string, object> Harvest(int uid)
        {
            const string act = "harvest";
            if (!manual) return ManualResult(false, act, "manual_off", "自动模式", "自动模式");
            EnsureComputed();
            if (!by_uid.TryGetValue(uid, out var b)) return ManualResult(false, act, "missing", "建筑不存在", "建筑不存在");
            if (b.bid != "farm") return ManualResult(false, act, "phase", "不是农田", "不是农田");
            if (b.state != 1) return ManualResult(false, act, "phase", "还在施工", "还在施工");
            if (b.crop_phase != 2) return ManualResult(false, act, "phase", "作物未成熟", "作物未成熟");
            double yld = b.b.yield;
            if (stock + PendingAmount("goods") + yld > cap + EPS)
                return ManualResult(false, act, "cap", "cap", "仓库已满");
            flow["goods_in"] += yld;
            DsAdd("prod", yld);
            DsMapAdd("prod_by_type", b.bid, yld);
            CreateDrop("goods", yld, b.uid, b.bid, "harvest", "reclaim", b.x, b.y, b.is_true);
            harvests++;
            if (Prog != null)
                CreateDrop("xp", Prog.xp_farm_harvest, b.uid, b.bid, "harvest", "reclaim", b.x, b.y, b.is_true);
            b.crop_phase = 0;
            b.ripe_at = 0.0;
            UpdateProgression();
            ManualActionCount(act);
            return ManualResult(true, act, "ok", "", "收获 +" + yld.ToString("0.#") + " 货物", 0, 0);
        }

        public Dictionary<string, object> Restock(int uid)
        {
            const string act = "restock";
            if (!manual) return ManualResult(false, act, "manual_off", "自动模式", "自动模式");
            EnsureComputed();
            if (!by_uid.TryGetValue(uid, out var b)) return ManualResult(false, act, "missing", "建筑不存在", "建筑不存在");
            if (b.is_road || b.d.cat != "commerce") return ManualResult(false, act, "phase", "phase", "不是商铺");
            if (b.state != 1 || b.shop_phase != 0) return ManualResult(false, act, "phase", "phase", "当前不能补货");
            if (t + EPS < b.down_until) return ManualResult(false, act, "busy", "busy", "暂时无法营业");
            double n = ManualRules.RestockFor(b.bid);
            if (stock + EPS < n) return ManualResult(false, act, "stock", "stock", "库存不足");
            stock -= n;
            b.lot_goods = n;
            b.open_at = t;
            b.pending_income = 0.0;
            b.shop_phase = 1;
            if (ledger != null) LedgerAdd("restock", 0, -n, b.bid);
            ManualActionCount(act);
            return ManualResult(true, act, "ok", "", "-" + n.ToString("0.#") + " 库存", 0, -n);
        }

        public Dictionary<string, object> Collect(int uid)
        {
            const string act = "collect";
            if (!manual) return ManualResult(false, act, "manual_off", "自动模式", "自动模式");
            EnsureComputed();
            if (!by_uid.TryGetValue(uid, out var b)) return ManualResult(false, act, "missing", "建筑不存在", "建筑不存在");
            if (b.d.cat == "residence")
            {
                if (b.state != 1 || !b.income_ready || b.pending_cycles <= 0)
                    return ManualResult(false, act, "phase", "phase", "没有可收取的收益");
                double amt = b.pending_income;
                b.pending_income = 0.0;
                b.pending_cycles = 0;
                b.income_ready = false;
                // 不清空 next_income_at，保留当前周期进度
                if (amt > 0)
                {
                    rent_collects++;
                    CreateIncomeDrop(b, amt);
                }
                UpdateProgression();
                ManualActionCount(act);
                return ManualResult(true, act, "ok", "", "收取 +¥" + amt.ToString("0.##"), 0, 0);
            }
            if (b.d.cat == "commerce" && !b.is_road)
            {
                if (b.state != 1 || b.shop_phase != 2)
                    return ManualResult(false, act, "phase", "phase", "没有可收取的收入");
                double amt = b.pending_income;
                b.pending_income = 0.0;
                b.shop_phase = 0;
                b.lot_goods = 0.0;
                if (amt > 0)
                {
                    shop_batches++;
                    CreateIncomeDrop(b, amt);
                }
                UpdateProgression();
                ManualActionCount(act);
                return ManualResult(true, act, "ok", "", "收取 +¥" + amt.ToString("0.##"), 0, 0);
            }
            return ManualResult(false, act, "phase", "phase", "没有可收取的收益");
        }

        public Dictionary<string, object> ManualStateOf(int uid)
        {
            EnsureComputed();
            var o = new Dictionary<string, object>
            {
                ["uid"] = uid, ["bid"] = "", ["cat"] = "", ["mode"] = "other", ["phase"] = 0,
                ["can_act"] = false, ["action"] = "none", ["label"] = "", ["reason"] = "",
                ["progress"] = 0.0, ["amount"] = 0.0,
            };
            if (!by_uid.TryGetValue(uid, out var b)) { o["reason"] = "建筑不存在"; return o; }
            o["bid"] = b.bid; o["cat"] = b.d.cat; o["name"] = b.d.name;
            if (!manual) { o["reason"] = "自动模式"; return o; }
            var mr = ManualRules;
            if (b.d.cat == "residence" || b.d.cat == "commerce")
            {
                if (b.state != 1)
                {
                    int stages = b.build_stages > 0 ? b.build_stages : mr.StagesFor(b.bid, b.w * b.h);
                    int stage = Math.Max(0, Math.Min(stages, b.build_stage));
                    bool locked = !StageReady(b);
                    bool done = stage >= stages;
                    bool can = !locked && !done;
                    o["mode"] = "construction";
                    o["phase"] = stage;
                    o["stages"] = stages; o["stage"] = stage;
                    o["phase_text"] = stage + "/" + stages;
                    o["progress"] = stages > 0 ? (double)stage / stages : 1.0;
                    o["action"] = "advance";
                    o["can_act"] = can;
                    o["label"] = done ? "已完工" : (can ? "可施工" : "施工中");
                    o["reason"] = can || done ? "" : "施工中";
                    o["amount"] = Math.Max(0, stages - stage);
                    return o;
                }
                if (b.d.cat == "residence")
                {
                    o["mode"] = "residence";
                    if (b.income_ready)
                    {
                        o["phase"] = 1; o["can_act"] = true; o["action"] = "collect";
                        o["label"] = "可收取"; o["reason"] = ""; o["progress"] = 1.0;
                        o["amount"] = b.pending_income; o["pending_income"] = b.pending_income;
                    }
                    else
                    {
                        o["phase"] = 0; o["can_act"] = false; o["action"] = "none";
                        o["label"] = b.accessible ? "计时中" : "道路未连通";
                        o["reason"] = b.accessible ? "收益计时中" : "道路未接通";
                        double cyc = mr.residence_cycle_sec;
                        if (cyc > 0 && b.next_income_at > t)
                            o["progress"] = Math.Max(0.0, Math.Min(1.0, 1.0 - (b.next_income_at - t) / cyc));
                        else o["progress"] = 0.0;
                        o["amount"] = 0.0;
                        o["next_income_at"] = b.next_income_at;
                    }
                    return o;
                }
                o["mode"] = "shop";
                double n = mr.RestockFor(b.bid);
                o["restock"] = n;
                if (b.shop_phase == 1)
                {
                    o["phase"] = 1; o["can_act"] = false; o["action"] = "none";
                    o["label"] = "营业中"; o["reason"] = "营业中";
                    o["progress"] = n > 0 ? Math.Max(0.0, Math.Min(1.0, 1.0 - b.lot_goods / n)) : 0.0;
                    o["amount"] = b.pending_income;
                    o["pending_income"] = b.pending_income;
                    o["lot_goods"] = b.lot_goods;
                }
                else if (b.shop_phase == 2)
                {
                    o["phase"] = 2; o["can_act"] = true; o["action"] = "collect";
                    o["label"] = "可收取"; o["reason"] = ""; o["progress"] = 1.0;
                    o["amount"] = b.pending_income; o["pending_income"] = b.pending_income;
                }
                else
                {
                    bool busy = t + EPS < b.down_until;
                    bool enough = stock + EPS >= n;
                    bool can = !busy && enough;
                    o["phase"] = 0; o["can_act"] = can; o["action"] = "restock";
                    o["label"] = "需补货";
                    o["reason"] = busy ? "暂时无法营业" : (enough ? "" : "库存不足");
                    o["progress"] = 0.0; o["amount"] = n;
                }
                return o;
            }
            if (b.bid == "farm")
            {
                o["mode"] = "farm";
                o["crop"] = b.crop; o["yield"] = b.b.yield;
                if (b.state != 1)
                {
                    o["phase"] = 0; o["can_act"] = false; o["action"] = "none";
                    o["label"] = "施工中"; o["reason"] = "施工中";
                    return o;
                }
                if (b.crop_phase == 1)
                {
                    double cyc = b.b.cycle > 0 ? b.b.cycle
                        : (config.cropById.TryGetValue(b.crop ?? "", out var cd) ? cd.cycle : 0.0);
                    o["phase"] = 1; o["can_act"] = false; o["action"] = "none";
                    o["label"] = "生长中"; o["reason"] = "生长中";
                    o["progress"] = cyc > 0 ? Math.Max(0.0, Math.Min(1.0, 1.0 - (b.ripe_at - t) / cyc)) : 0.0;
                    o["amount"] = b.b.yield;
                    o["ripe_at"] = b.ripe_at;
                }
                else if (b.crop_phase == 2)
                {
                    bool room = stock + PendingAmount("goods") + b.b.yield <= cap + EPS;
                    o["phase"] = 2; o["can_act"] = room; o["action"] = "harvest";
                    o["label"] = "可收获"; o["reason"] = room ? "" : "仓库已满";
                    o["progress"] = 1.0; o["amount"] = b.b.yield;
                }
                else
                {
                    o["phase"] = 0; o["can_act"] = true; o["action"] = "plant";
                    o["label"] = "可种植"; o["reason"] = ""; o["progress"] = 0.0;
                    o["amount"] = b.b.yield;
                }
                return o;
            }
            return o;
        }

        public Dictionary<string, object> DoAction(int uid, string action = null)
        {
            EnsureComputed();
            string act = action ?? "";
            if (!manual) return ManualResult(false, act, "manual_off", "自动模式", "自动模式");
            if (!by_uid.ContainsKey(uid)) return ManualResult(false, act, "missing", "建筑不存在", "建筑不存在");
            if (act.Length == 0)
            {
                var ms = ManualStateOf(uid);
                act = ms.TryGetValue("action", out var av) ? av as string ?? "none" : "none";
            }
            Dictionary<string, object> res;
            switch (act)
            {
                case "advance": res = AdvanceStage(uid); break;
                case "plant": res = Plant(uid, null); break;
                case "harvest": res = Harvest(uid); break;
                case "restock": res = Restock(uid); break;
                case "collect": res = Collect(uid); break;
                case "none": return ManualResult(false, "none", "none", "暂无可执行操作", "暂无可执行操作");
                default: return ManualResult(false, act, "unknown", "未知操作", "未知操作");
            }
            return res;
        }
    }
}
