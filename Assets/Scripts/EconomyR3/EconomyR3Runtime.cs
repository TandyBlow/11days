using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EconomyR3
{
    // Owns the r2_rec engine inside SampleScene and bridges it with GameManager / BuildManager /
    // BuildingInstance. All economy results come from ER3Engine ticks; legacy timers are bypassed.
    public class EconomyR3Runtime : MonoBehaviour
    {
        public static EconomyR3Runtime Instance { get; private set; }
        public static bool Active => Instance != null && Instance.engine != null;
        // -1 默认跟随运行参数，0 强制自动，1 强制手动
        public static int ForceManualOverride = -1;

        public static bool CommandLineHas(string key) => EconomyR3Mode.HasArg(key);

        public static bool ResolveManualMode()
        {
            if (ForceManualOverride == 0) return false;
            if (ForceManualOverride == 1) return true;
            if (CommandLineHas("-r3auto")) return false;
            // JSON enabled 默认 false 仅作离线数据缺省；正式运行默认手动经营
            return true;
        }

        private void ApplyManualMode()
        {
            if (engine != null) engine.manual = ResolveManualMode();
        }

        public ER3Engine engine;
        public ER3Config config;
        public ER3Map map;
        public ER3FixedTime clock = new ER3FixedTime();
        public EconomyR3Panel panel;
        public string notice = "";
        public string lastNotice = "";
        // R12.1.1 multi-building plan draft; editing freezes the economy until confirm/cancel.
        public ER3PlanDraft planDraft;
        public static bool PlanFreeze { get; private set; }
        public bool PlanActive => planDraft != null;
        public int lastSettledDay;
        public int mapMismatches = -1;
        // Test/replay hook invoked right after each engine tick; null in normal play.
        public static Action<ER3Engine> AfterTick;
        public event Action<List<Dictionary<string, object>>> ComboFirstDiscovered;
        public event Action<int, string> BuildingReady;
        public event Action<Dictionary<string, object>> PlanCommitted;
        public event Action<int, string, Dictionary<string, object>> ActionPerformed;
        // Perf probes (ms), filled only with -r3perf.
        public double lastAdvanceMs, lastFlushMs, lastVisualSyncMs, lastRoadRefreshMs;
        private readonly System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
        private bool perfProbe;

        private readonly Dictionary<int, BuildingInstance> byUid = new Dictionary<int, BuildingInstance>();
        private readonly Dictionary<int, string> skinByUid = new Dictionary<int, string>();
        private readonly Dictionary<BuildingInstance, int> uidOf = new Dictionary<BuildingInstance, int>();
        private readonly Dictionary<int, int> prevState = new Dictionary<int, int>();
        private bool restoringSave;
        private List<BuildingSaveData> pendingVisualStates;
        private double pendingRestoredElapsed = -1;
        private float hudSyncAt;
        private float visualSyncAt;
        private int pendingSettleNoticeDay = -1;
        private int skipAdvanceFrame = -1;
        private HashSet<string> comboKeysPrev;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            TryCreate();
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name == "SampleScene") TryCreate();
            };
        }

        private static void TryCreate()
        {
            if (!EconomyR3Mode.Enabled) return;
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<EconomyR3Runtime>() != null) return;
            var go = new GameObject("[EconomyR3]");
            go.AddComponent<EconomyR3Runtime>();
        }

        private void Awake()
        {
            Instance = this;
            config = EconomyR3Mode.Config;
            map = EconomyR3Mode.RealMap;
            perfProbe = EconomyR3Mode.HasArg("-r3perf");
            ApplyManualMode();
            GameManager.OnDayStart += OnDayStart;
            GameManager.OnDayEnd += OnDayEnd;
        }

        private void Start()
        {
            var bm = BuildManager.Instance;
            if (bm != null && bm.GetGrid() != null)
            {
                mapMismatches = ER3RealMap.CountMismatches(map, bm.GetGrid());
                if (mapMismatches != 0) Debug.LogError("[R3] real map vs live grid mismatch cells=" + mapMismatches);
            }
            if (EconomyR3Mode.HasArg("-r3dumpmap"))
            {
                string outDir = EconomyR3Mode.ArgValue("-r3out") ?? ".";
                try
                {
                    Directory.CreateDirectory(outDir);
                    File.WriteAllText(Path.Combine(outDir, "real_map_dump.json"), ER3Json.Write(map.ToJson(), false));
                    Debug.Log("[R3] map dumped hash=" + map.terrainHash);
                }
                catch (Exception e) { Debug.LogError("[R3] dump map failed: " + e.Message); }
            }
            if (WatercolorBuildingMap.Formal) R55TreeOcclusionDirector.EnsureExists();
            panel = gameObject.AddComponent<EconomyR3Panel>();
            panel.Build();
            EconomyR3Api.RaiseStateChanged();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameManager.OnDayStart -= OnDayStart;
            GameManager.OnDayEnd -= OnDayEnd;
        }

        private int DayTicks => config != null ? (int)config.rules.day_seconds : 120;

        public float DayTimeRemaining
        {
            get { return GameManager.Instance != null ? GameManager.Instance.DayTimeRemaining : 0f; }
        }

        // ------------------------------------------------------------------ day lifecycle

        private void OnDayStart(int day)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            MobileUIR5.R1236DirectInteract.Reset();
            if (restoringSave)
            {
                restoringSave = false;
                clock.speed = 1.0;
                SyncHud();
                SyncAllVisuals();
                EconomyR3Api.RaiseStateChanged();
                return;
            }
            if (engine == null)
            {
                skinByUid.Clear();
                engine = new ER3Engine(map, config, playthrough: gm.isNewGamePlus ? 2 : 1, init_fountain: true);
                ApplyManualMode();
                clock.Reset(0, 0);
                SpawnBuilding(engine.fountain);
                engine.EnsureComputed();
                SyncHud();
                SyncAllVisuals();
                Debug.Log($"[R3] new game p{gm.isNewGamePlus} funds={engine.funds} stock={engine.stock} fountain={engine.fountain.x},{engine.fountain.y}");
            }
            else if (engine.day < day)
            {
                while (engine.day < day) { engine.Tick(); if (AfterTick != null) AfterTick(engine); }
                clock.Reset(0, 0);
                engine.EnsureComputed();
                SyncHud();
                SyncAllVisuals();
            }
            else
            {
                clock.Reset(0, 0);
            }
            skipAdvanceFrame = Time.frameCount + 1; // 新一天先完整呈现一帧
            if (panel != null)
            {
                panel.OnDayStarted(day);
            }
            EconomyR3Api.RaiseStateChanged();
        }

        private void OnDayEnd(int day)
        {
            if (engine == null) return;
            engine.StabilizeDropsBeforeDayEnd();
            int endT = day * DayTicks;
            int guard = 0;
            if (perfProbe) sw.Restart();
            while (engine.t < endT && engine.day <= day && guard < 1000)
            {
                engine.Tick();
                if (AfterTick != null) AfterTick(engine);
                guard++;
            }
            if (perfProbe) { sw.Stop(); lastFlushMs = sw.Elapsed.TotalMilliseconds; }
            if (day >= 9 && engine.HasPendingDrops) engine.CreditAllPendingDrops();
            engine.EnsureComputed();
            SyncHud();
            SyncAllVisuals();
            lastSettledDay = day;
            pendingSettleNoticeDay = day;
            EconomyR3Api.RaiseDaySettled(day);
            EconomyR3Api.RaiseStateChanged();
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || engine == null) return;
            if (Time.timeScale > 0f) ER3Engine.wall_clock += Time.deltaTime;
            if (ForceManualOverride >= 0 && engine.manual != (ForceManualOverride == 1))
                engine.manual = ForceManualOverride == 1;
            bool dayIntro = MobileUIR5.R5MobileUI.Instance != null && MobileUIR5.R5MobileUI.Instance.dayIntro != null
                && MobileUIR5.R5MobileUI.Instance.dayIntro.Visible;
            float simDt = MobileUIR5.R5TimeControl.SimDeltaTime;
            if (simDt > 0f && gm.CurrentState == GameState.Normal && !FreeBuildMode.Active
                && !PrologueBridge.TailActive && !gm.DawnChoicePending && !gm.DayStartPending && !restoringSave
                && !dayIntro && !PlanActive && Time.frameCount != skipAdvanceFrame)
            {
                AdvanceRealtime(simDt);
            }
            if (Time.unscaledTime >= hudSyncAt)
            {
                hudSyncAt = Time.unscaledTime + 0.1f;
                SyncHud();
            }
            if (Time.unscaledTime >= visualSyncAt)
            {
                visualSyncAt = Time.unscaledTime + 0.25f;
                SyncAllVisuals();
            }
            if (pendingSettleNoticeDay >= 0 && panel != null && panel.IsBuilt)
            {
                ShowDaySettlementToast(pendingSettleNoticeDay);
                pendingSettleNoticeDay = -1;
            }
            if (panel != null && panel.IsBuilt) panel.Frame();
            if (notice.Length > 0 && panel != null && panel.IsBuilt)
            {
                lastNotice = notice;
                panel.ShowNotice(notice);
                Debug.Log("[R3] notice: " + notice);
                notice = "";
            }
        }

        public void AdvanceRealtime(double dt)
        {
            if (engine == null || dt <= 0 || PlanActive) return;
            clock.totalTime += dt * clock.speed;
            int target = (int)Math.Floor(clock.totalTime + 1e-6);
            GameManager gm = GameManager.Instance;
            int gameDay = gm != null ? gm.day : engine.day;
            int maxT = gameDay * DayTicks;
            int n = Math.Min(target - clock.ticksDone, Math.Max(0, maxT - engine.t));
            if (n <= 0) return;
            clock.ticksDone += n;
            if (perfProbe) sw.Restart();
            for (int i = 0; i < n; i++)
            {
                engine.Tick();
                if (AfterTick != null) AfterTick(engine);
            }
            if (perfProbe) { sw.Stop(); lastAdvanceMs = sw.Elapsed.TotalMilliseconds; }
            engine.EnsureComputed();
            SyncHud();
            SyncAllVisuals();
            EconomyR3Api.RaiseTicked();
            EconomyR3Api.RaiseStateChanged();
        }

        private void ShowDaySettlementToast(int day)
        {
            var rows = engine.daily;
            if (rows == null || rows.Count == 0) return;
            Dictionary<string, object> row = null;
            foreach (var r in rows) if (J.Int(r, "day") == day) { row = r; break; }
            if (row == null) return;
            HudDirector.Toast($"第{day}天结算：收入 {J.Num(row, "gross_income"):0.0} · 支出 {J.Num(row, "spend"):0.0} · 现金 {J.Num(row, "funds"):0.00}");
        }

        // ------------------------------------------------------------------ hud sync

        public static int FloorInt(double v) => (int)Math.Floor(v + 1e-6);

        public void SyncHud()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || engine == null) return;
            int money = FloorInt(engine.funds);
            int goods = FloorInt(engine.stock);
            int pop = engine.TotalPop();
            bool changed = gm.money != money || gm.goods != goods || gm.population != pop;
            gm.money = money;
            gm.goods = goods;
            gm.population = pop;
            if (changed && gm.uiManager != null) gm.uiManager.UpdateAllDisplays(money, goods);
        }

        // ------------------------------------------------------------------ instance bindings

        public string BaseId(BuildingData data)
        {
            if (data == null) return null;
            const string suffix = "_True";
            string name = data.name.EndsWith(suffix, StringComparison.Ordinal)
                ? data.name.Substring(0, data.name.Length - suffix.Length)
                : data.name;
            string skinBase;
            if (R6SkinCatalog.TryBaseId(name, out skinBase)) return skinBase;
            return name;
        }

        public BuildingData DataFor(string bid, bool isTrue)
        {
            var db = EconomyR3Mode.Database;
            string name = isTrue ? bid + UnlockManager.TrueVersionSuffix : bid;
            foreach (var d in db.allBuildings) if (d != null && d.name == name) return d;
            BuildingData skin = R6SkinCatalog.DataFor(bid, isTrue, db);
            if (skin != null) return skin;
            if (isTrue && UnlockManager.Instance != null) return UnlockManager.Instance.GetTrueVersionByName(name);
            return null;
        }

        public BuildingInstance InstanceForUid(int uid)
        {
            byUid.TryGetValue(uid, out var inst);
            return inst;
        }

        public string SkinIdForUid(int uid)
        {
            string skinId;
            return skinByUid.TryGetValue(uid, out skinId) ? skinId : null;
        }

        public int UidFor(BuildingInstance inst)
        {
            if (inst == null) return -1;
            return uidOf.TryGetValue(inst, out int uid) ? uid : -1;
        }

        private BuildingInstance SpawnBuilding(ER3Building b)
        {
            if (b == null) return null;
            BuildingData data = null;
            string skinId;
            if (skinByUid.TryGetValue(b.uid, out skinId) && !string.IsNullOrEmpty(skinId))
            {
                data = DataFor(skinId, b.is_true);
                if (data == null) Debug.LogWarning("[R3] skin data missing for " + skinId + ", fallback " + b.bid);
            }
            if (data == null) data = DataFor(b.bid, b.is_true);
            if (data == null)
            {
                Debug.LogError("[R3] no BuildingData for " + b.bid + (b.is_true ? "_True" : ""));
                return null;
            }
            var bm = BuildManager.Instance;
            var grid = bm != null ? bm.GetGrid() : null;
            Vector3 pos = grid != null ? grid.GetWorldPosition(b.x, b.y) : Vector3.zero;
            GameObject go = Instantiate(data.prefab, pos, Quaternion.identity, bm != null ? bm.buildingParent : null);
            var inst = go.GetComponent<BuildingInstance>();
            if (inst == null)
            {
                Debug.LogError("[R3] prefab for " + b.bid + " has no BuildingInstance");
                Destroy(go);
                return null;
            }
            BindPlaced(inst, data, b.uid);
            ApplyPendingVisualState(inst, data, b.x, b.y);
            if (b.d != null && b.d.swap_footprint)
            {
                R56Storefront store = inst.GetComponent<R56Storefront>();
                if (store != null) store.SetState(b.rot);
                else
                {
                    R55Orientable orient = inst.GetComponent<R55Orientable>();
                    if (orient != null) orient.SetState(b.rot);
                }
            }
            if (grid != null)
            {
                FountainZone.RegisterOnGrid(grid, data, b.x, b.y, b.w, b.h, inst);
            }
            if (b.is_road) inst.RefreshRoadSprite();
            return inst;
        }

        private void ApplyPendingVisualState(BuildingInstance inst, BuildingData data, int x, int y)
        {
            if (pendingVisualStates == null || inst == null || data == null) return;
            for (int i = 0; i < pendingVisualStates.Count; i++)
            {
                BuildingSaveData s = pendingVisualStates[i];
                if (s == null || s.gridX != x || s.gridY != y || s.buildingName != data.name) continue;
                R56Storefront store = inst.GetComponent<R56Storefront>();
                if (store != null) store.SetState(s.rotation);
                else
                {
                    R55Orientable orient = inst.GetComponent<R55Orientable>();
                    if (orient != null) orient.SetState(s.rotation);
                }
                return;
            }
        }

        public void BindPlaced(BuildingInstance inst, BuildingData data, int uid)
        {
            inst.Er3Init(data, uid);
            byUid[uid] = inst;
            uidOf[inst] = uid;
            string skinId = R6SkinCatalog.SkinIdOf(data != null ? data.name : null);
            if (skinId != null) skinByUid[uid] = skinId;
            if (engine != null && engine.by_uid.TryGetValue(uid, out var b))
            {
                inst.Er3SetConstructing(b.state == 0 && !b.is_road);
                inst.Er3SetConnected(IsConnectedVisual(b));
                // 落地/读档首帧就切工地外观，不等 0.25s 同步
                if (engine.manual) R123ConstructionVisual.Set(inst, b);
                prevState[uid] = b.state;
            }
            SyncHud();
        }

        private static bool IsConnectedVisual(ER3Building b)
        {
            if (b.d.cat == "residence" || b.d.cat == "commerce") return b.accessible;
            return true;
        }

        public void ClearBindings()
        {
            byUid.Clear();
            uidOf.Clear();
            prevState.Clear();
        }

        // Announce newly formed combos with toast, sfx and gold sparkle on members.
        private void SyncComboFeedback(bool announce)
        {
            if (engine == null) return;
            var discovered = announce ? engine.ClaimNewComboDiscoveries() : null;
            var cur = new HashSet<string>();
            foreach (var inst in engine.combo_instances)
            {
                string key = (string)inst["combo"] + ":" + string.Join(",", (List<int>)inst["uids"]);
                if (!cur.Add(key)) continue;
                if (!announce || comboKeysPrev == null || comboKeysPrev.Contains(key)) continue;
                string name = (string)inst["name"], effect = "";
                if (engine.r12 != null && engine.r12.comboById.TryGetValue((string)inst["combo"], out var def)) effect = def.effect;
                HudDirector.Toast("组合“" + name + "”成型！" + effect);
                AudioManager.PlaySfx("harvest", 0.7f);
                foreach (int u in (List<int>)inst["uids"])
                {
                    if (!byUid.TryGetValue(u, out var inst2) || inst2 == null) continue;
                    FeedbackFx.Crystal(inst2.transform.position + Vector3.up * 0.4f, new Color(1f, 0.82f, 0.35f, 0.95f), 5, 0.55f);
                }
            }
            comboKeysPrev = cur;
            if (discovered != null && discovered.Count > 0)
            {
                try { ComboFirstDiscovered?.Invoke(discovered); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        public void SyncAllVisuals()
        {
            if (engine == null) return;
            if (perfProbe) sw.Restart();
            SyncComboFeedback(true);
            foreach (var b in engine.buildings)
            {
                if (!byUid.TryGetValue(b.uid, out var inst) || inst == null) continue;
                bool constructing = b.state == 0 && !b.is_road;
                if (inst.Er3Constructing != constructing)
                {
                    inst.Er3SetConstructing(constructing);
                    if (!constructing && prevState.TryGetValue(b.uid, out int ps) && ps == 0 && b.state == 1)
                    {
                        inst.PlayPlacementPop();
                        FeedbackFx.Crystal(inst.transform.position + Vector3.up * 0.25f,
                            new Color(0.9f, 0.82f, 0.6f, 0.9f), 6, 0.6f);
                        try { BuildingReady?.Invoke(b.uid, b.bid); }
                        catch (Exception e) { Debug.LogException(e); }
                    }
                }
                inst.Er3SetConnected(IsConnectedVisual(b));
                if (engine.manual) R123ConstructionVisual.Set(inst, b);
                prevState[b.uid] = b.state;
            }
            if (perfProbe) { sw.Stop(); lastVisualSyncMs = sw.Elapsed.TotalMilliseconds; }
        }

        public void RefreshRoadSprites()
        {
            if (perfProbe) sw.Restart();
            foreach (var kv in byUid)
            {
                var inst = kv.Value;
                if (inst != null && inst.GetBuildingData() != null && inst.GetBuildingData().buildingType == BuildingType.Road)
                    inst.RefreshRoadSprite();
            }
            if (perfProbe) { sw.Stop(); lastRoadRefreshMs = sw.Elapsed.TotalMilliseconds; }
        }

        // ------------------------------------------------------------------ placement API (called by BuildManager hooks)

        public bool CanPlaceBuilding(BuildingData data, int x, int y, int ignoreUid = -1)
        {
            return CanPlaceBuildingRot(data, x, y, 0, ignoreUid);
        }

        public bool CanPlaceBuildingRot(BuildingData data, int x, int y, int rot, int ignoreUid = -1)
        {
            if (engine == null || data == null) return false;
            string bid = BaseId(data);
            bool isTrue = data.isTrueVersion;
            if (!config.byId.ContainsKey(bid)) return false;
            if (isTrue)
            {
                if (!engine.TrueAllowed(bid)) return false;
            }
            else if (!engine.Unlocked(bid)) return false;
            if (!engine.CanPlace(bid, x, y, ignoreUid, rot)) return false;
            if (ignoreUid < 0)
            {
                double cost = engine.UnitCost(bid, isTrue) ?? 0.0;
                if (engine.funds + ER3Engine.EPS < cost) return false;
            }
            return true;
        }

        public string DenyReason(BuildingData data, int x, int y, int ignoreUid = -1)
        {
            return DenyReasonRot(data, x, y, 0, ignoreUid);
        }

        public string DenyReasonRot(BuildingData data, int x, int y, int rot, int ignoreUid = -1)
        {
            if (engine == null || data == null) return "无法建造";
            string bid = BaseId(data);
            if (engine.Def(bid) == null) return "未知建筑";
            return engine.PlaceDenyReason(bid, x, y, rot, data.isTrueVersion, ignoreUid) ?? "无法建造";
        }

        public int EnginePlace(BuildingData data, int x, int y, int rot = 0)
        {
            if (engine == null || data == null) return -1;
            string bid = BaseId(data);
            ER3Building b = engine.Place(bid, x, y, is_true: data.isTrueVersion, rot: rot);
            if (b == null) return -1;
            engine.MarkActed();
            engine.EnsureComputed();
            SyncComboFeedback(true);
            return b.uid;
        }

        public bool CanMoveTo(BuildingInstance inst, int x, int y)
        {
            int uid = UidFor(inst);
            if (engine == null || uid < 0 || !engine.by_uid.TryGetValue(uid, out var b) || b.is_gift) return false;
            int rot = InstanceRotation(inst, b);
            if (b.x == x && b.y == y && b.rot == rot) return true;
            double fee = engine.MoveFeeFor(b);
            if (fee > 0 && engine.funds + ER3Engine.EPS < fee) return false;
            return engine.CanPlace(b.bid, x, y, uid, rot);
        }

        public string MoveDenyReason(BuildingInstance inst, int x, int y)
        {
            int uid = UidFor(inst);
            if (engine == null || uid < 0 || !engine.by_uid.TryGetValue(uid, out var b)) return "无法移动";
            if (b.is_gift) return "不能移动这栋建筑";
            int rot = InstanceRotation(inst, b);
            string deny = engine.PlaceDenyReason(b.bid, x, y, rot, b.is_true, uid);
            if (deny != null) return deny;
            double fee = engine.MoveFeeFor(b);
            if (fee > 0 && engine.funds + ER3Engine.EPS < fee) return "现金不足（搬迁费 " + fee.ToString("0.##") + "）";
            return "无法移动";
        }

        private static int InstanceRotation(BuildingInstance inst, ER3Building b)
        {
            R56Storefront store = inst != null ? inst.GetComponent<R56Storefront>() : null;
            if (store != null) return store.Orientation;
            R55Orientable orient = inst != null ? inst.GetComponent<R55Orientable>() : null;
            return orient != null ? (orient.State & 1) : (b != null ? b.rot : 0);
        }

        public bool IsGift(BuildingInstance inst)
        {
            int uid = UidFor(inst);
            return uid >= 0 && engine != null && engine.by_uid.TryGetValue(uid, out var b) && b.is_gift;
        }

        public bool EngineMove(BuildingInstance inst, int x, int y)
        {
            int uid = UidFor(inst);
            if (engine == null || uid < 0) return false;
            ER3Building b = null;
            engine.by_uid.TryGetValue(uid, out b);
            int rot = InstanceRotation(inst, b);
            bool ok = engine.Move(uid, x, y, rot: rot);
            if (ok)
            {
                if (engine.last_move_fee > 0)
                    HudDirector.Toast("搬迁 " + b.d.name + "：花费 " + engine.last_move_fee.ToString("0.##") + " · 今日免费搬迁剩余 " + engine.FreeMovesLeft);
                engine.MarkActed();
                engine.EnsureComputed();
                SyncComboFeedback(true);
                SyncHud();
                SyncAllVisuals();
                EconomyR3Api.RaiseStateChanged();
            }
            return ok;
        }

        // Returns refund, or -1 when the building cannot be demolished.
        public double EngineDemolish(BuildingInstance inst)
        {
            int uid = UidFor(inst);
            if (engine == null || uid < 0 || !engine.by_uid.TryGetValue(uid, out var b)) return -1;
            if (b.is_gift) return -1;
            double refund = engine.Demolish(uid);
            engine.MarkActed();
            byUid.Remove(uid);
            skinByUid.Remove(uid);
            if (inst != null) uidOf.Remove(inst);
            prevState.Remove(uid);
            engine.EnsureComputed();
            SyncComboFeedback(true);
            SyncHud();
            SyncAllVisuals();
            EconomyR3Api.RaiseStateChanged();
            return refund;
        }

        public bool SetCrop(int uid, string crop)
        {
            if (engine == null) return false;
            bool ok = engine.SetCrop(uid, crop);
            if (ok)
            {
                engine.MarkActed();
                engine.EnsureComputed();
                SyncAllVisuals();
                EconomyR3Api.RaiseStateChanged();
            }
            return ok;
        }

        public void OnBuildingClicked(BuildingInstance inst)
        {
            int uid = UidFor(inst);
            if (uid < 0 || engine == null || !engine.by_uid.ContainsKey(uid)) return;
            if (panel != null) panel.ShowBuilding(uid);
            inst.PlayPlacementPop();
        }

        public Dictionary<string, object> DoBuildingAction(int uid, string action = null)
        {
            if (engine == null)
                return new Dictionary<string, object>
                {
                    ["ok"] = false, ["action"] = action ?? "", ["code"] = "missing", ["reason"] = "尚未开始经营",
                    ["label"] = "尚未开始经营", ["funds_gain"] = 0.0, ["stock_delta"] = 0.0, ["finished"] = false,
                };
            if (ForceManualOverride >= 0) engine.manual = ForceManualOverride == 1;
            // 动画中重复点击也每段推进一次：跳过阶段冷却
            if (engine.manual && engine.by_uid.TryGetValue(uid, out var advB)
                && advB.state == 0 && !advB.is_road && advB.build_stage < advB.build_stages
                && (string.IsNullOrEmpty(action) || action == "advance"))
            {
                advB.stage_until = 0.0;
                advB.stage_wall_until = 0.0;
            }
            var res = engine.DoAction(uid, action);
            if (res != null && J.Bool(res, "ok"))
            {
                // 先挂牌尘雾遮挡，SyncAllVisuals 会暂留旧阶段图直到切换时刻
                if (engine.manual && J.Str(res, "action", "") == "advance")
                {
                    BuildingInstance inst = InstanceForUid(uid);
                    ER3Building rb;
                    if (inst != null && engine.by_uid.TryGetValue(uid, out rb)) R1236ConstructionSmoke.Play(inst, rb);
                }
                engine.EnsureComputed();
                SyncHud();
                SyncAllVisuals();
                EconomyR3Api.RaiseStateChanged();
                string act = J.Str(res, "action", action ?? "");
                try { ActionPerformed?.Invoke(uid, act, res); }
                catch (Exception e) { Debug.LogException(e); }
            }
            return res;
        }

        // ------------------------------------------------------------------ R12.1.1 plan draft API

        public bool BeginPlan()
        {
            if (engine == null || planDraft != null) return false;
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState != GameState.Normal) return false;
            planDraft = new ER3PlanDraft(engine);
            PlanFreeze = true;
            return true;
        }

        public void CancelPlan()
        {
            if (planDraft == null) return;
            planDraft.Cancel();
            planDraft = null;
            PlanFreeze = false;
            SyncHud();
            SyncAllVisuals();
            EconomyR3Api.RaiseStateChanged();
        }

        public Dictionary<string, object> PreviewPlan()
        {
            if (planDraft == null) return null;
            return planDraft.Preview();
        }

        public bool PlanUndo()
        {
            return planDraft != null && planDraft.Undo();
        }

        public Dictionary<string, object> CommitPlan()
        {
            if (planDraft == null || engine == null) return null;
            var changed = planDraft.ChangedMoves();
            var olds = new List<int[]>();
            foreach (var m in changed)
                if (engine.by_uid.TryGetValue(m.uid, out var b)) olds.Add(new[] { m.uid, b.x, b.y, b.w, b.h });
            var res = planDraft.Commit();
            if (res != null && J.Bool(res, "committed"))
            {
                ApplyPlanVisuals(olds);
                planDraft = null;
                PlanFreeze = false;
                engine.MarkActed();
                SyncComboFeedback(true);
                SyncHud();
                SyncAllVisuals();
                RefreshRoadSprites();
                EconomyR3Api.RaiseStateChanged();
                SaveManager.RecordSkip("CommitPlan", "mid-day-save-disabled");
                try { PlanCommitted?.Invoke(res); }
                catch (Exception e) { Debug.LogException(e); }
            }
            return res;
        }

        // Move building instances on the live grid to match committed engine positions.
        private void ApplyPlanVisuals(List<int[]> olds)
        {
            var bm = BuildManager.Instance;
            var grid = bm != null ? bm.GetGrid() : null;
            if (grid == null) return;
            var moved = new List<ER3Building>();
            foreach (var o in olds)
                if (engine.by_uid.TryGetValue(o[0], out var b)) moved.Add(b);
            foreach (var o in olds) grid.ClearObjectArea(o[1], o[2], o[3], o[4]);
            foreach (var b in moved)
            {
                if (!byUid.TryGetValue(b.uid, out var inst) || inst == null) continue;
                var data = inst.GetBuildingData();
                if (data == null) continue;
                inst.transform.position = grid.GetWorldPosition(b.x, b.y);
                inst.transform.rotation = Quaternion.identity;
                var store = inst.GetComponent<R56Storefront>();
                if (store != null) store.SetState(b.rot);
                else
                {
                    var orient = inst.GetComponent<R55Orientable>();
                    if (orient != null) orient.SetState(b.rot);
                }
                FountainZone.RegisterOnGrid(grid, data, b.x, b.y, b.w, b.h, inst);
                var sorter = inst.GetComponent<IsometricSorter>();
                if (sorter != null) sorter.UpdateSortOrder();
                inst.UpdateRoadConnectionStatus();
                if (b.is_road) inst.RefreshRoadSprite();
            }
            GameManager.Instance?.RecalculatePopulation();
        }

        // ------------------------------------------------------------------ save / restore

        public void FillSaveData(SaveData data)
        {
            if (engine == null || data == null) return;
            GameManager gm = GameManager.Instance;
            var root = new Dictionary<string, object>
            {
                ["r3_version"] = 1,
                ["config_version"] = config.version,
                ["config_schema"] = config.schema,
                ["map_kind"] = map.kind,
                ["map_hash"] = map.terrainHash,
                ["engine"] = engine.ExportState(),
                ["day_timer"] = gm != null ? (double)gm.DayTimeRemaining : (double)config.rules.day_seconds,
                ["day_duration"] = gm != null ? (double)gm.dayDuration : config.rules.day_seconds,
                ["saved_at_utc"] = DateTime.UtcNow.ToString("o"),
            };
            if (skinByUid.Count > 0)
            {
                var skins = new Dictionary<string, object>();
                foreach (var kv in skinByUid) skins[kv.Key.ToString()] = kv.Value;
                root["r6_skins"] = skins;
            }
            data.economyR3State = ER3Json.Write(root, false);
        }

        // 最近一次 PreLoad 失败原因（旧版存档 / R3 损坏）；不再自动备份或改写原文件
        public string LastPreLoadError { get; private set; } = "";
        public bool LastPreLoadLegacy { get; private set; }

        // Called from GameManager.LoadGameState before field assignment. Returns false on unreadable/incompatible save.
        public bool PreLoad(SaveData data, out SaveData restored)
        {
            restored = data;
            LastPreLoadError = "";
            LastPreLoadLegacy = false;
            planDraft = null;
            PlanFreeze = false;
            skinByUid.Clear();
            comboKeysPrev = null;
            pendingVisualStates = null;
            pendingRestoredElapsed = -1;
            restoringSave = false;
            engine = null;
            if (data == null)
            {
                LastPreLoadError = "存档为空";
                return false;
            }
            if (string.IsNullOrEmpty(data.economyR3State))
            {
                LastPreLoadError = "旧版经营存档无法迁移（v" + data.version + "，第" + data.day + "天）";
                LastPreLoadLegacy = true;
                Debug.LogWarning("[R3] " + LastPreLoadError);
                return false;
            }
            try
            {
                var root = J.Obj(ER3Json.Parse(data.economyR3State));
                if (root == null) throw new FormatException("r3 state root missing");
                int ver = J.Int(root, "r3_version", 0);
                if (ver != 1) throw new FormatException("unsupported r3 save version " + ver);
                string mapHash = J.Str(root, "map_hash");
                if (!string.IsNullOrEmpty(mapHash) && mapHash != map.terrainHash)
                    throw new FormatException("map hash mismatch " + mapHash + " vs " + map.terrainHash);
                var engState = J.Obj(root, "engine");
                if (engState == null) throw new FormatException("engine state missing");
                engine = ER3Engine.FromState(engState, config, map, manualOverride: ResolveManualMode());
                BackupIfLegacyPlazaOccupied(engine);
                data.isNewGamePlus = engine.ng;
                var skinObj = J.Obj(root, "r6_skins");
                if (skinObj != null)
                {
                    foreach (var kv in skinObj)
                    {
                        int suid;
                        string sid = kv.Value as string;
                        ER3Building eb;
                        string skinBase;
                        if (!int.TryParse(kv.Key, out suid) || string.IsNullOrEmpty(sid)
                            || !engine.by_uid.TryGetValue(suid, out eb)
                            || !R6SkinCatalog.TryBaseId(sid, out skinBase) || skinBase != eb.bid)
                        {
                            Debug.LogWarning("[R3] ignored invalid r6 skin entry " + kv.Key + "=" + kv.Value);
                            continue;
                        }
                        skinByUid[suid] = sid;
                    }
                }
                double dur = J.Num(root, "day_duration", config.rules.day_seconds);
                double rem = J.Num(root, "day_timer", dur);
                int localTicks = engine.t - (engine.day - 1) * DayTicks;
                if (localTicks < 0) localTicks = 0;
                if (data.checkpoint)
                {
                    clock.Reset(0.0, 0);
                    pendingRestoredElapsed = -1;
                    restoringSave = engine.day != data.resumeDay;
                    if (restoringSave)
                        Debug.LogWarning("[R3] checkpoint day mismatch engine=" + engine.day + " resumeDay=" + data.resumeDay);
                }
                else
                {
                    double elapsed = Math.Max(0.0, dur - rem);
                    clock.Reset(elapsed, localTicks);
                    pendingRestoredElapsed = elapsed;
                    restoringSave = true;
                }
                pendingVisualStates = data.placedBuildings;
                Debug.Log($"[R3] restore day={engine.day} t={engine.t} funds={engine.funds:0.##} stock={engine.stock:0.##} buildings={engine.buildings.Count}");
                return true;
            }
            catch (Exception e)
            {
                LastPreLoadError = "R3 存档损坏或不兼容（" + e.Message + "）";
                Debug.LogError("[R3] " + LastPreLoadError);
                engine = null;
                skinByUid.Clear();
                restoringSave = false;
                pendingVisualStates = null;
                pendingRestoredElapsed = -1;
                planDraft = null;
                PlanFreeze = false;
                return false;
            }
        }

        // 旧存档广场内已有建筑/道路保留不动，首次加载前备份原始存档文件
        private void BackupIfLegacyPlazaOccupied(ER3Engine eng)
        {
            if (eng == null) return;
            int n = 0;
            foreach (var b in eng.buildings)
            {
                if (b.bid == "fountain") continue;
                if (FountainZone.HitsPlaza(b.x, b.y, b.w, b.h)) n++;
            }
            if (n == 0) return;
            string path = SaveManager.GetSaveFilePath();
            if (!File.Exists(path)) return;
            string dir = Path.GetDirectoryName(path);
            string backup = Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + ".r11_2_plaza_backup.json");
            try
            {
                if (!File.Exists(backup)) File.Copy(path, backup, false);
                Debug.LogWarning("[R3] legacy plaza occupants kept=" + n + " backup=" + Path.GetFileName(backup));
            }
            catch (Exception e) { Debug.LogError("[R3] plaza backup failed: " + e.Message); }
        }

        public void RestoreWorld()
        {
            if (engine == null) return;
            ClearBindings();
            var bm = BuildManager.Instance;
            var grid = bm != null ? bm.GetGrid() : null;
            if (grid == null) return;
            foreach (var b in engine.buildings) SpawnBuilding(b);
            pendingVisualStates = null;
            RefreshRoadSprites();
            SyncHud();
            SyncAllVisuals();
            EconomyR3Api.RaiseStateChanged();
        }

        // GameManager.StartNewDay hook: remaining real seconds to apply after restore.
        public static bool ConsumeRestoredDayTimer(out float remaining, float currentDuration)
        {
            remaining = 0f;
            if (Instance == null || Instance.pendingRestoredElapsed < 0) return false;
            double elapsed = Instance.pendingRestoredElapsed;
            Instance.pendingRestoredElapsed = -1;
            remaining = Mathf.Clamp(currentDuration - (float)elapsed, 0.01f, currentDuration);
            return true;
        }

        // ------------------------------------------------------------------ day-10 snapshot

        public Dictionary<string, object> day10Snapshot;

        public void OnFinaleStart()
        {
            if (engine == null) return;
            if (day10Snapshot == null) day10Snapshot = BuildDay10Snapshot();
            string outDir = EconomyR3Mode.ArgValue("-r3out");
            if (!string.IsNullOrEmpty(outDir))
            {
                try
                {
                    Directory.CreateDirectory(outDir);
                    File.WriteAllText(Path.Combine(outDir, "day10_snapshot.json"), ER3Json.Write(day10Snapshot, true));
                }
                catch (Exception e) { Debug.LogError("[R3] write day10 snapshot failed: " + e.Message); }
            }
            Debug.Log($"[R3] finale start day={engine.day} buildings={engine.buildings.Count} pop={engine.TotalPop()} funds={engine.funds:0.##} snapshotKeys={day10Snapshot.Count}");
            EconomyR3Api.RaiseStateChanged();
        }

        public Dictionary<string, object> BuildDay10Snapshot()
        {
            var snap = new Dictionary<string, object>();
            if (engine == null) return snap;
            engine.EnsureComputed();
            var blds = new List<object>();
            foreach (var b in engine.buildings)
            {
                var bd = new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["name"] = b.d.name, ["is_true"] = b.is_true,
                    ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["rot"] = b.rot, ["state"] = b.state,
                    ["paid"] = b.paid, ["accessible"] = b.accessible,
                    ["pop"] = b.d.cat == "residence" ? (int)b.b.pop : 0,
                    ["income_per_min"] = Math.Round(b.b.income_ps * 60.0, 3),
                    ["price"] = Math.Round(b.b.price, 4),
                    ["sales_per_min"] = Math.Round(b.b.sales_ps * 60.0, 3),
                    ["yield"] = b.b.yield, ["cycle"] = b.b.cycle, ["crop"] = b.crop,
                    ["scenery"] = Math.Round(b.b.scenery, 3),
                    ["effects"] = new List<string>(b.effects),
                    ["defense"] = new Dictionary<string, object>
                    {
                        ["legacy_role"] = LegacyRoleName(b),
                        ["legacy_no_tower"] = LegacyNoTower(b),
                        ["integration"] = EconomyR3Text.DefenseIntegration(b.d),
                        ["defense_range"] = b.d.defense_range,
                        ["tower_dur"] = b.d.tower_dur, ["tower_dmg"] = b.d.tower_dmg,
                        ["tower_interval"] = b.d.tower_interval, ["tower_range"] = b.d.tower_range,
                        ["tower_text"] = b.d.tower_text,
                    },
                };
                blds.Add(bd);
            }
            var roads = new List<object>();
            foreach (var b in engine.buildings)
            {
                if (!b.is_road) continue;
                roads.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["x"] = b.x, ["y"] = b.y, ["accessible"] = b.accessible,
                });
            }
            snap["schema"] = "economy-r3-day10-snapshot-1";
            snap["day"] = engine.day;
            snap["t"] = engine.t;
            snap["funds"] = Math.Round(engine.funds, 4);
            snap["stock"] = Math.Round(engine.stock, 4);
            snap["cap"] = engine.cap;
            snap["pop"] = engine.TotalPop();
            snap["funds_int"] = GameManager.Instance != null ? GameManager.Instance.money : FloorInt(engine.funds);
            snap["goods_int"] = GameManager.Instance != null ? GameManager.Instance.goods : FloorInt(engine.stock);
            snap["buildings"] = blds;
            snap["roads"] = roads;
            snap["fountain"] = engine.fountain != null
                ? new Dictionary<string, object> { ["uid"] = engine.fountain.uid, ["x"] = engine.fountain.x, ["y"] = engine.fountain.y, ["w"] = engine.fountain.w, ["h"] = engine.fountain.h }
                : null;
            snap["heart"] = engine.first_build_day.ContainsKey("heart_of_sea")
                ? new Dictionary<string, object> { ["built_day"] = engine.first_build_day["heart_of_sea"] }
                : null;
            snap["daily"] = engine.ExportState()["daily"];
            snap["playthrough"] = engine.ng ? 2 : 1;
            snap["is_new_game_plus"] = engine.ng;
            snap["story"] = new Dictionary<string, object>
            {
                ["suggestion_count"] = SuggestionTracker.ShownCount,
                ["misleading_count"] = SuggestionTracker.MisleadingCount,
                ["day"] = GameManager.Instance != null ? GameManager.Instance.day : engine.day,
                ["has_completion_flag"] = SaveManager.HasCompletionFlag(),
            };
            snap["defense"] = engine.DefenseSummary();
            snap["summary"] = engine.FinalizeGame();
            var ef = new Dictionary<string, object>
            {
                ["money"] = GameManager.Instance != null ? GameManager.Instance.money : 0,
                ["goods"] = GameManager.Instance != null ? GameManager.Instance.goods : 0,
                ["population"] = GameManager.Instance != null ? GameManager.Instance.population : 0,
                ["isNewGamePlus"] = GameManager.Instance != null && GameManager.Instance.isNewGamePlus,
            };
            snap["existing_combat_entry"] = new Dictionary<string, object>
            {
                ["finale_manager"] = FinaleManager.Instance != null,
                ["tower_role_enum"] = "TowerRole { Single, Aoe, Slow, Protect, Support }",
                ["pending_r3_skills"] = PendingSkillIds(),
                ["legacy_roles"] = ef,
            };
            return snap;
        }

        private List<string> PendingSkillIds()
        {
            var l = new List<string>();
            foreach (var d in config.buildings)
                if (EconomyR3Text.DefenseIntegration(d).StartsWith("pending")) l.Add(d.id);
            return l;
        }

        private static string LegacyRoleName(ER3Building b)
        {
            if (b.d.no_tower) return "none";
            if (b.d.cat == "road") return "none";
            if (b.d.id == "fountain") return "Slow";
            if (b.d.id == "heart_of_sea") return "heart_landmark";
            if (b.d.id == "big_tree") return "Single";
            if (b.d.id == "lookout") return "Aoe";
            if (b.d.id == "well" || b.d.id == "clinic" || b.d.id == "bench") return "Protect";
            if (b.d.id == "market" || b.d.id == "flowerbed" || b.d.id == "lamp") return "Support";
            if (b.d.id == "clock_tower") return "Slow";
            if (b.is_true) return b.d.cat == "residence" ? "Protect" : "Support";
            if (b.d.cat == "residence" || b.d.cat == "commerce") return "body";
            if (b.d.cat == "production") return "none";
            return "none";
        }

        private static bool LegacyNoTower(ER3Building b)
        {
            if (b.d.no_tower) return true;
            if (b.d.cat == "road") return true;
            if (b.d.id == "fountain" || b.d.id == "heart_of_sea") return true;
            if (b.d.id == "well" || b.d.id == "clinic" || b.d.id == "bench"
                || b.d.id == "market" || b.d.id == "flowerbed" || b.d.id == "lamp" || b.d.id == "clock_tower") return false;
            if (b.d.cat == "public" || b.d.cat == "production") return true;
            return b.d.cat == "scenery" && b.d.id != "big_tree" && b.d.id != "lookout";
        }
    }
}
