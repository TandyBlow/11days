using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using D10 = Day10;

namespace Day10R7
{
    // Day-10 entry, ending handoff and single-run guards for the R7 flow.
    public class R7Day10Flow : MonoBehaviour
    {
        public static R7Day10Flow Instance { get; private set; }
        public static R7BattleController LastController;
        public static R7BattleSummary LastSummary;
        public static string EndingKind = "";
        public static bool StoryEndingStarted;
        public static bool NeutralShown;
        public static string NeutralTitle = "";
        public static string NeutralBody = "";
        public static bool KiraAllowed = true;
        public R7BattleController controller;
        public bool IsLive { get; private set; }
        public bool Begun { get; private set; }
        bool endingRoutineStarted;
        bool openingRequested;

        public static void ResetStatics()
        {
            Instance = null; LastController = null; LastSummary = null;
            EndingKind = ""; StoryEndingStarted = false; NeutralShown = false;
            NeutralTitle = ""; NeutralBody = "";
            KiraAllowed = true;
            R7FinaleStats.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void BootReset()
        {
            ResetStatics();
            R7Day10Mode.ResetStatics();
        }

        public static void StartLive()
        {
            StartLiveInternal(false);
        }

        // R7.1：从第九日结算连续进入，保留玩家镜头并播放开场演出
        public static void StartLiveOpening()
        {
            StartLiveInternal(true);
        }

        static void StartLiveInternal(bool opening)
        {
            if (Instance != null && Instance.Begun)
            {
                Debug.LogWarning("[R7] StartLive ignored: flow already started");
                return;
            }
            LastController = null; LastSummary = null; EndingKind = "";
            StoryEndingStarted = false; NeutralShown = false; NeutralTitle = ""; NeutralBody = "";
            R7FinaleStats.Clear();
            var go = new GameObject("[R7Day10Flow]");
            Instance = go.AddComponent<R7Day10Flow>();
            Instance.openingRequested = opening;
            Instance.BeginLiveInternal();
        }

        void BeginLiveInternal()
        {
            EconomyR3.EconomyR3Runtime rt = EconomyR3.EconomyR3Runtime.Instance;
            if (rt != null) rt.OnFinaleStart();
            string descriptor;
            Dictionary<string, object> stats;
            D10.Snapshot snap = R7TownSnapshotBuilder.LoadLive(out descriptor, out stats);
            if (snap == null)
            {
                Debug.LogError("[R7] live snapshot build failed");
                return;
            }
            BeginWithSnapshot(snap, descriptor, stats, true);
        }

        public void BeginWithSnapshot(D10.Snapshot snap, string descriptor, Dictionary<string, object> stats, bool live)
        {
            if (Begun)
            {
                Debug.LogWarning("[R7] BeginWithSnapshot ignored: duplicate entry");
                return;
            }
            Begun = true;
            Instance = this;
            IsLive = live;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.UpdateGameState(GameState.Finale);
            if (UIManager.Instance != null)
            {
                UIManager.Instance.HideGameUIForFinale();
            }
            if (KiraController.Instance != null) KiraController.Instance.gameObject.SetActive(false);
            FinaleManager legacyFinale = FindObjectOfType<FinaleManager>();
            if (legacyFinale != null && legacyFinale.gameObject.activeInHierarchy) legacyFinale.gameObject.SetActive(false);
            BuildManager bm = BuildManager.Instance;
            GridSystem grid = bm != null ? bm.GetGrid() : null;
            if (grid != null)
            {
                foreach (PlacedObject po in grid.GetAllPlacedObjects())
                {
                    BuildingInstance inst = po != null ? po.GetInstance() : null;
                    if (inst != null) inst.EnterFinalePresentation();
                }
            }
            HudDirector.ClearFlights();
            FeedbackFx.ClearAll();

            bool ng = (gm != null && gm.isNewGamePlus) || D10.Json.Int(snap.raw, "playthrough", 1) >= 2;
            bool heartBuilt = D10.Json.Bool(snap.raw, "hasHeartOfSea", false);
            KiraAllowed = ng && heartBuilt;
            D10.Day10Config cfg = R7Day10Mode.BuildConfig(ng);
            cfg.kiraHolyFireEnabled = KiraAllowed;
            cfg.kiraAutoCast = KiraAllowed;
            string scen = R7Day10Mode.ArgValue("-r5scenario");
            bool autoPause = string.IsNullOrEmpty(scen) || R7Day10Mode.HasArg("-r7autopause");

            if (R7Day10Mode.HasArg("-r7openingdemo")) openingRequested = true;
            var battleGo = new GameObject("[R7Battle]");
            controller = battleGo.AddComponent<R7BattleController>();
            controller.openingRequested = openingRequested;
            controller.Initialize(snap, cfg, descriptor, stats, autoPause);
            LastController = controller;
            if (!live && gm != null) gm.population = controller.sim.populationRequested;
            R7BattleController.Finished += OnBattleFinished;
            if (!openingRequested) StartCoroutine(IntroRoutine());
            Debug.Log("[R7] battle start snapshot=" + snap.id + " source=" + descriptor + " buildings=" + snap.buildings.Count
                + " seed=" + cfg.seed + " ng=" + ng + " heart=" + heartBuilt + " kiraAllowed=" + KiraAllowed
                + " scheme=" + cfg.endingScheme + " live=" + live + " opening=" + openingRequested);
        }

        IEnumerator IntroRoutine()
        {
            while (controller != null && !controller.initialized) yield return null;
            Camera cam = Camera.main;
            CameraController cc = cam != null ? cam.GetComponent<CameraController>() : null;
            if (cam != null && controller != null && controller.snap != null)
            {
                Bounds b = TownBounds(controller.snap);
                Vector3 center = b.center;
                float size = Mathf.Clamp(Mathf.Max(b.extents.y, b.extents.x / Mathf.Max(0.1f, cam.aspect)) * 1.2f, 3.4f, 6.8f);
                if (cc != null)
                {
                    cc.SetCinematic(true);
                    yield return cc.MoveToView(new Vector3(center.x, center.y, -10f), size, 1.0f);
                    cc.SetCinematic(false);
                }
                else
                {
                    cam.transform.position = new Vector3(center.x, center.y, -10f);
                    cam.orthographicSize = size;
                }
            }
            if (UIManager.Instance != null)
            {
                yield return UIManager.Instance.FadeScreen(false, 0.5f);
            }
        }

        Bounds TownBounds(D10.Snapshot snap)
        {
            R7BattleWorld w = controller.world;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (D10.SnapshotBuilding b in snap.buildings)
            {
                Vector3[] pts = new Vector3[]
                {
                    w.CellToWorld(b.x, b.y), w.CellToWorld(b.x + b.w, b.y),
                    w.CellToWorld(b.x, b.y + b.h), w.CellToWorld(b.x + b.w, b.y + b.h)
                };
                foreach (Vector3 p in pts)
                {
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                }
            }
            Vector3[] fpts = new Vector3[]
            {
                w.CellToWorld(snap.fx, snap.fy), w.CellToWorld(snap.fx + snap.fw, snap.fy),
                w.CellToWorld(snap.fx, snap.fy + snap.fh), w.CellToWorld(snap.fx + snap.fw, snap.fy + snap.fh)
            };
            foreach (Vector3 p in fpts)
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            if (minX > maxX) return new Bounds(new Vector3(1.1f, 0.2f, 0f), new Vector3(8f, 4f, 0f));
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(minX, minY, -1f), new Vector3(maxX, maxY, 1f));
            return bounds;
        }

        void OnBattleFinished(R7BattleController c)
        {
            if (endingRoutineStarted) return;
            endingRoutineStarted = true;
            LastController = c;
            LastSummary = c != null ? c.summary : null;
            R7FinaleStats.Set(c, IsLive);
            string res = c != null && c.summary != null ? c.summary.outcome : (c != null ? c.sim.outcome : "timeout");
            string ending = c != null && c.summary != null ? c.summary.ending : "none";
            if (res == "empty" && R7Day10Mode.EmptyAsBad) ending = "bad";
            if (ending == "good" || ending == "bad" || ending == "true")
            {
                EndingKind = ending;
                StoryEndingStarted = true;
                Debug.Log("[R7] battle finished outcome=" + res + " ending=" + ending + " rawOutcome=" + (c != null && c.summary != null ? c.summary.rawOutcome : "?") + " rawEnding=" + (c != null && c.summary != null ? c.summary.rawEnding : "?"));
                StartCoroutine(StoryEndingRoutine(c, ending));
                return;
            }
            NeutralShown = true;
            EndingKind = "none";
            string title, body;
            BuildNeutral(c, res, out title, out body);
            NeutralTitle = title; NeutralBody = body;
            if (c != null)
            {
                c.report["final_ending_used"] = "none";
                if (c.hud != null) c.hud.ShowResultSheet(title, body);
            }
            Debug.Log("[R7] battle finished neutral outcome=" + res + " reason=" + (c != null ? c.sim.outcomeReason : "") + " title=" + title);
        }

        void BuildNeutral(R7BattleController c, string res, out string title, out string body)
        {
            D10.DestroySimulation sim = c.sim;
            R7BattleSummary s = c.summary;
            int total = sim.monsters.Count;
            int stranded = sim.strandedList.Count;
            int blocked = sim.blockedHousesInfo.Count;
            int reachable = s != null ? s.reachableResidents : Mathf.Max(0, total - stranded);
            int destroyed = s != null ? s.buildingsDestroyed : sim.buildingsDestroyed;
            int bTotal = s != null ? s.buildingsTotal : sim.AttackableTotal;
            int rescued = s != null ? s.rescued : sim.rescuedCount;
            int dissipated = s != null ? s.dissipated : sim.dissipatedCount;
            if (res == "empty")
            {
                title = total > 0 ? "第十日 · 无人抵达喷泉" : "第十日 · 无人出发";
                body = "可抵达喷泉的居民 " + reachable + " / 总人口 " + total
                    + "\n无法到达 " + stranded + " · 被阻断住宅 " + blocked
                    + "\n可攻击建筑 " + Mathf.Max(0, bTotal - destroyed) + "/" + bTotal
                    + "\n原因：" + sim.outcomeReason;
            }
            else if (res == "blocked")
            {
                title = "第十日 · 道路不通";
                body = "被阻断住宅 " + blocked + " 栋\n总人口 " + total + " · 无法到达 " + stranded
                    + "\n可攻击建筑 " + Mathf.Max(0, bTotal - destroyed) + "/" + bTotal
                    + "\n原因：" + sim.outcomeReason;
            }
            else
            {
                title = "第十日 · 审判停滞";
                body = "战斗时长 " + sim.now.ToString("0.0") + " 秒"
                    + "\n可攻击建筑 " + Mathf.Max(0, bTotal - destroyed) + "/" + bTotal
                    + "\n获救 " + rescued + " · 消散 " + dissipated
                    + "\n原因：" + sim.outcomeReason;
            }
        }

        IEnumerator StoryEndingRoutine(R7BattleController c, string kind)
        {
            FinalePresentation pres = FindObjectOfType<FinalePresentation>();
            if (pres == null) pres = FinalePresentation.Create();
            if (c != null && c.world != null) c.world.CleanupForEnding();
            if (c != null && c.hud != null) c.hud.HideForEnding();
            AudioManager.StopHeartbeat();
            if (kind == "good")
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayEndingSting("good");
                SaveManager.SetCompletionFlag();
                yield return new WaitForSecondsRealtime(1.0f);
                pres.PrepareForEndingTour();
                yield return EndingTour.Play("good");
                yield return pres.ShowEnding("good", "审判结束了。火没有碰你的岛。");
            }
            else if (kind == "bad")
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayEndingSting("bad");
                SaveManager.SetCompletionFlag();
                yield return new WaitForSecondsRealtime(1.2f);
                pres.PrepareForEndingTour();
                yield return EndingTour.Play("bad");
                yield return pres.ShowEnding("bad", "一切归于沉寂。\n沉寂。");
            }
            else
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayEndingSting("true");
                SaveManager.DeleteCompletionFlag();
                SaveManager.DeleteSaveData();
                yield return new WaitForSecondsRealtime(1.2f);
                pres.PrepareForEndingTour();
                yield return EndingTour.Play("true");
                yield return pres.ShowEnding("true", "你记起来了。\n火焰散尽，她终于得到解脱。\n岛屿迎来了真正的黎明。");
            }
            R7FinaleStats.Clear();
            Time.timeScale = 1f;
            SceneManager.LoadScene(ResolveMenuScene());
        }

        public static string ResolveMenuScene()
        {
            if (Application.CanStreamedLevelBeLoaded("MainMenu_Waterline")) return "MainMenu_Waterline";
            if (Application.CanStreamedLevelBeLoaded(PrologueSwitch.MenuScene)) return PrologueSwitch.MenuScene;
            return "MainMenu_Waterline";
        }

        public static void RequestReturnToMenu()
        {
            if (LastController != null && LastController.world != null) LastController.world.CleanupForEnding();
            if (LastController != null && LastController.hud != null) LastController.hud.HideForEnding();
            Time.timeScale = 1f;
            AudioManager.StopHeartbeat();
            SceneManager.LoadScene(ResolveMenuScene());
        }

        void OnDestroy()
        {
            R7BattleController.Finished -= OnBattleFinished;
            if (Instance == this) Instance = null;
        }
    }
}
