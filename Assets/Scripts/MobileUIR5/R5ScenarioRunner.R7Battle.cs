using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Day10R7;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    public partial class R5ScenarioRunner
    {
        private IEnumerator R7Shot(R7BattleController c, string file)
        {
            if (R7Day10Mode.ArgValue("-r7noshots") == "1") yield break;
            if (c != null) c.suspendPerf = true;
            yield return ShotWin(file);
            if (c != null) c.suspendPerf = false;
        }

        private static string R7EndingTitle(string ending)
        {
            return ending == "true" ? "真结局" : ending == "bad" ? "坏结局" : ending == "good" ? "好结局" : "";
        }

        private static int R7GridCounts(out int buildingCount, out int roads, out int farms)
        {
            buildingCount = 0; roads = 0; farms = 0;
            if (BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null) return 0;
            foreach (PlacedObject o in BuildManager.Instance.GetGrid().GetAllPlacedObjects())
            {
                var data = o.GetBuildingData();
                if (o.GetInstance() == null || data == null) continue;
                if (data.buildingType == BuildingType.Road) roads++;
                else if (data.buildingType == BuildingType.Farmland) farms++;
                else buildingCount++;
            }
            return buildingCount;
        }

        private Dictionary<string, object> R7BattleReportSummary(R7BattleController c, int maxViews, int maxFx)
        {
            var r = new Dictionary<string, object>
            {
                ["outcome"] = c.summary != null ? c.summary.outcome : c.sim.outcome,
                ["ending"] = c.summary != null ? c.summary.ending : "none",
                ["rawOutcome"] = c.summary != null ? c.summary.rawOutcome : c.sim.outcome,
                ["rawEnding"] = c.summary != null ? c.summary.rawEnding : c.sim.ending,
                ["outcomeReason"] = c.summary != null ? c.summary.outcomeReason : c.sim.outcomeReason,
                ["durationSeconds"] = c.summary != null ? c.summary.durationSeconds : c.sim.now,
                ["populationRequested"] = c.sim.populationRequested, ["populationAllocated"] = c.sim.populationAllocated,
                ["populationBasis"] = c.sim.populationBasis,
                ["residentsTotal"] = c.summary != null ? c.summary.residentsTotal : c.sim.monsters.Count,
                ["reachableResidents"] = c.summary != null ? c.summary.reachableResidents : 0,
                ["strandedResidents"] = c.summary != null ? c.summary.strandedResidents : 0,
                ["strandedDuringBattle"] = c.summary != null ? c.summary.strandedDuringBattle : 0,
                ["rescued"] = c.summary != null ? c.summary.rescued : 0,
                ["dissipated"] = c.summary != null ? c.summary.dissipated : 0,
                ["attacksLanded"] = c.summary != null ? c.summary.attacksLanded : 0,
                ["buildingsTotal"] = c.summary != null ? c.summary.buildingsTotal : c.sim.AttackableTotal,
                ["buildingsDestroyed"] = c.summary != null ? c.summary.buildingsDestroyed : c.sim.buildingsDestroyed,
                ["buildingsSurvived"] = c.summary != null ? c.summary.buildingsSurvived : 0,
                ["heartBuilt"] = c.summary != null && c.summary.heartBuilt,
                ["heartAlive"] = c.summary != null && c.summary.heartAlive,
                ["kiraCasts"] = c.sim.kiraCasts, ["kiraRescued"] = c.sim.kiraRescued,
                ["waveCount"] = c.summary != null ? c.summary.waveCount : (c.sim.waves != null ? c.sim.waves.Length : 0),
                ["events"] = c.sim.events.Count, ["seed"] = c.cfg.seed,
                ["snapshot_id"] = c.snapshotSourceId, ["snapshot_descriptor"] = c.snapshotDescriptor,
                ["max_resident_views"] = maxViews, ["max_fx"] = maxFx,
                ["warnings"] = c.sim.warnings.Count + (c.sim.L != null ? c.sim.L.warnings.Count : 0), ["blockedHouses"] = c.sim.blockedHousesInfo.Count,
                ["invalidReasons"] = c.summary != null ? new List<object>(c.summary.invalidReasons.ConvertAll(x => (object)x)) : new List<object>(),
                ["anomalies"] = c.summary != null ? new List<object>(c.summary.anomalies.ConvertAll(x => (object)x)) : new List<object>(),
                ["art01"] = c.world != null ? c.world.Art01Report() : null,
                ["art03"] = c.report != null && c.report.ContainsKey("art03") ? c.report["art03"] : (c.world != null ? c.world.CollapseReport() : null),
                ["realSeconds"] = Math.Round(c.battleRealSeconds, 2),
                ["perf"] = c.report.ContainsKey("perf") ? c.report["perf"] : null,
                ["prep"] = c.report.ContainsKey("prep") ? c.report["prep"] : null,
                ["snapshot_stats"] = c.snapshotStats,
            };
            return r;
        }

        private class R7EndingView
        {
            public bool neutral;
            public Button retBtn;
            public string title = "", body = "", stats = "", stats2 = "";
        }

        private IEnumerator R7WaitEnding(R7BattleController c, R7EndingView v)
        {
            float endAt = Time.unscaledTime + 120f;
            while (Time.unscaledTime < endAt)
            {
                yield return null;
                if (R7Day10Flow.StoryEndingStarted)
                {
                    FinalePresentation pres = FindObjectOfType<FinalePresentation>();
                    if (pres != null && F9EndingReady(pres, out v.retBtn, out v.title, out v.body, out v.stats, out v.stats2)) yield break;
                }
                else if (R7Day10Flow.NeutralShown && c != null && c.hud != null && c.hud.ResultVisible)
                {
                    v.neutral = true;
                    v.title = c.hud.ResultTitleText;
                    v.body = c.hud.ResultBodyText;
                    v.retBtn = F9FindButtonByText("回到主菜单");
                    yield break;
                }
            }
        }

        private IEnumerator R7Full9BattleAndEnding(GameManager gm, EconomyR3Runtime r3, ER3Engine e, float t0, List<float> battleDts, List<float> endingDts)
        {
            float battleStart = Time.unscaledTime;
            bool sawFinale = false, shotA = false, shotB = false;
            int maxViews = 0, maxFx = 0;
            R7BattleController ctl = null;
            float deadline = Time.unscaledTime + 900f;
            while (Time.unscaledTime < deadline)
            {
                yield return null;
                battleDts.Add(Time.unscaledDeltaTime);
                ctl = R7BattleController.Instance;
                if (ctl == null) continue;
                if (!sawFinale) { sawFinale = true; f9TransLog.Add("r7_finale_start day=" + gm.day + " t=" + e.t + " real=" + F9Rel(t0)); }
                if (ctl.world != null)
                {
                    maxViews = Math.Max(maxViews, ctl.world.ActiveResidentViews);
                    maxFx = Math.Max(maxFx, ctl.world.ActiveFxCount);
                }
                if (!shotA && ctl.sim != null && ctl.sim.now >= 8.0) { shotA = true; yield return R7Shot(ctl, "full9_day10_r7_battle_a.png"); }
                if (!shotB && ctl.sim != null && ctl.sim.now >= 45.0) { shotB = true; yield return R7Shot(ctl, "full9_day10_r7_battle_b.png"); }
                if (ctl.finished) break;
            }
            F9Check("f9 r7 battle controller ran", ctl != null && sawFinale, "ctl=" + (ctl != null) + " sawFinale=" + sawFinale);
            F9Check("f9 r7 legacy finale manager inactive", FinaleManager.Instance == null || !FinaleManager.Instance.gameObject.activeInHierarchy, "");
            if (ctl == null) yield break;
            string outcome = ctl.summary != null ? ctl.summary.outcome : ctl.sim.outcome;
            string ending = ctl.summary != null ? ctl.summary.ending : "none";
            f9Report["battle"] = R7BattleReportSummary(ctl, maxViews, maxFx);
            var ev = new R7EndingView();
            yield return R7WaitEnding(ctl, ev);
            bool neutral = ev.neutral; Button retBtn = ev.retBtn; string title = ev.title, body = ev.body, stats = ev.stats, stats2 = ev.stats2;
            F9Check("f9 r7 ending reached after battle", !string.IsNullOrEmpty(title), "title=" + title + " outcome=" + outcome + " ending=" + ending);
            if (neutral)
            {
                F9Check("f9 r7 neutral outcome", outcome == "empty" || outcome == "blocked" || outcome == "timeout", "outcome=" + outcome);
                yield return R7Shot(ctl, "full9_ending_r7_" + outcome + ".png");
                f9Report["ending"] = new Dictionary<string, object> { ["kind"] = "none", ["title"] = title, ["body"] = body, ["outcome"] = outcome };
                if (retBtn != null) { F9ClickButton(retBtn, "r7-neutral-return"); yield return WaitReal(0.5f); }
                yield break;
            }
            string expKind = outcome == "victory" ? ending : "bad";
            F9Check("f9 r7 ending title matches summary", title == R7EndingTitle(expKind), "title=" + title + " expect=" + R7EndingTitle(expKind) + " outcome=" + outcome + " ending=" + ending);
            F9Check("f9 r7 destroy outcome valid", ctl.summary != null && !ctl.summary.invalid && ctl.summary.rawOutcome != "invalid" && ctl.summary.rawOutcome != "stalled",
                "rawOutcome=" + (ctl.summary != null ? ctl.summary.rawOutcome : "null") + " invalid=" + (ctl.summary != null && ctl.summary.invalid) + " reasons=" + (ctl.summary != null ? string.Join(";", ctl.summary.invalidReasons.ToArray()) : ""));
            int buildingCount, roads, farms;
            R7GridCounts(out buildingCount, out roads, out farms);
            Dictionary<string, object> sum = null;
            bool sumFromSnap = false;
            if (r3.day10Snapshot != null)
            {
                object so;
                if (r3.day10Snapshot.TryGetValue("summary", out so)) { sum = so as Dictionary<string, object>; sumFromSnap = sum != null; }
            }
            if (sum == null) sum = e.summary_data;
            if (sum == null) sum = e.FinalizeGame();
            int totalIncome = Mathf.RoundToInt((float)J.Num(sum, "total_income"));
            int resIncome = Mathf.RoundToInt((float)J.Num(sum, "income_res"));
            int shopIncome = Mathf.RoundToInt((float)J.Num(sum, "income_shop"));
            int spend = Mathf.RoundToInt((float)J.Num(sum, "total_spend"));
            int refund = Mathf.RoundToInt((float)J.Num(sum, "total_refund"));
            double prod = J.Num(sum, "total_prod");
            double sold = J.Num(sum, "total_sold");
            double life = e.flow != null && e.flow.ContainsKey("goods_life") ? e.flow["goods_life"] : 0;
            int shortage = J.Int(sum, "shortage_events");
            int pop = J.Int(sum, "final_pop", gm.population);
            int funds = Mathf.RoundToInt((float)J.Num(sum, "final_funds", gm.money));
            var counts = J.Obj(sum, "final_counts");
            int r3Roads = 0, r3Farms = 0;
            if (counts != null) { r3Roads = (int)J.Num(counts, "road"); r3Farms = (int)J.Num(counts, "farm"); }
            int aliveN = buildingCount;
            int spawnedN = ctl.summary.reachableResidents;
            int killedN = ctl.summary.dissipated;
            int battleBuildingsN = buildingCount;
            int finalBuildingsN = J.Int(sum, "final_buildings", battleBuildingsN);
            string expLeft = "第 " + gm.day + " 日\n剩余建筑 " + aliveN + "/" + Mathf.Max(battleBuildingsN, finalBuildingsN) + "\n居民 " + pop
                + "\n道路 " + r3Roads + " · 农田 " + r3Farms + "\n商品生产 " + R5Fmt.Num(prod) + "\n商品销售 " + R5Fmt.Num(sold)
                + "\n生活消耗 " + R5Fmt.Num(life);
            string expRight = "累计经营收入 " + totalIncome + "\n住宅收入 " + resIncome + "\n商业收入 " + shopIncome
                + "\n建造支出 " + spend + "\n拆除退款 " + refund + "\n缺粮 " + shortage + " 次\n金币 " + funds + " · 影子 " + killedN + "/" + spawnedN;
            F9Check("f9 r7 ending stats from day10 snapshot", sumFromSnap && stats == expLeft && stats2 == expRight,
                "snap=" + sumFromSnap + " leftEq=" + (stats == expLeft) + " rightEq=" + (stats2 == expRight)
                + " | shownL=[" + stats.Replace("\n", "/") + "] expL=[" + expLeft.Replace("\n", "/") + "]"
                + " | shownR=[" + stats2.Replace("\n", "/") + "] expR=[" + expRight.Replace("\n", "/") + "]");
            F9Check("f9 r7 ending stats real economy values", totalIncome > 0 && resIncome > 0 && shopIncome > 0 && spend > 0 && prod > 0 && sold > 0 && life > 0 && pop > 0 && r3Roads > 0 && r3Farms > 0,
                "income=" + totalIncome + " res=" + resIncome + " shop=" + shopIncome + " spend=" + spend + " pop=" + pop + " roads=" + r3Roads + " farms=" + r3Farms);
            F9Check("f9 r7 ending income split consistent", Math.Abs(totalIncome - (resIncome + shopIncome)) <= 1, "total=" + totalIncome + " parts=" + (resIncome + shopIncome));
            F9Check("f9 r7 live snapshot from engine", ctl.snapshotDescriptor == "live_er3_engine" && ctl.snapshotSourceId == "live_day10",
                "desc=" + ctl.snapshotDescriptor + " id=" + ctl.snapshotSourceId + " stats=" + Day10.Json.Write(ctl.snapshotStats, false));
            f9Report["ending"] = new Dictionary<string, object>
            {
                ["title"] = title, ["kind"] = expKind, ["body"] = body, ["stats_left"] = stats, ["stats_right"] = stats2,
                ["expected_left"] = expLeft, ["expected_right"] = expRight, ["summary_from_day10_snapshot"] = sumFromSnap,
                ["r7_outcome"] = outcome, ["r7_ending"] = ending,
                ["r7_rawOutcome"] = ctl.summary.rawOutcome, ["r7_rawEnding"] = ctl.summary.rawEnding,
                ["r7_buildings_destroyed"] = ctl.summary.buildingsDestroyed, ["r7_buildings_total"] = ctl.summary.buildingsTotal,
                ["r7_stranded"] = ctl.summary.strandedResidents, ["r7_stranded_in_battle"] = ctl.summary.strandedDuringBattle,
                ["summary"] = new Dictionary<string, object>
                {
                    ["total_income"] = totalIncome, ["income_res"] = resIncome, ["income_shop"] = shopIncome,
                    ["total_spend"] = spend, ["total_refund"] = refund, ["total_prod"] = prod, ["total_sold"] = sold,
                    ["goods_life"] = life, ["shortage_events"] = shortage, ["final_pop"] = pop, ["final_funds"] = funds,
                    ["road"] = r3Roads, ["farm"] = r3Farms, ["alive"] = aliveN, ["spawned"] = spawnedN, ["killed"] = killedN,
                },
            };
            yield return WaitReal(0.5f);
            yield return R7Shot(ctl, "full9_ending_r7_" + expKind + ".png");
            float e0 = Time.unscaledTime;
            while (Time.unscaledTime - e0 < 0.4f) { endingDts.Add(Time.unscaledDeltaTime); yield return null; }
            bool clicked = retBtn != null && F9ClickButton(retBtn, "ending-return");
            if (!clicked && retBtn != null) { retBtn.onClick.Invoke(); clicked = true; Debug.Log("[R5Full9] ending return fallback onClick"); }
            Debug.Log("[R5Full9] r7 ending return clicked=" + clicked);
        }

        private IEnumerator RunR7Battle()
        {
            Application.runInBackground = true;
            float t0 = Time.realtimeSinceStartup;
            R7BattleController c = null;
            float wait = 0f;
            while (wait < 25f && (c = R7BattleController.Instance) == null)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            Check("r7 fixture flow started", c != null && c.initialized && c.world != null,
                "ctl=" + (c != null) + " fixture=" + R7Day10Mode.FixtureName + " useR7=" + R7Day10Mode.UseR7);
            Check("r7 mode default on for r7 scenario", R7Day10Mode.UseR7, "use=" + R7Day10Mode.UseR7);
            Check("r7 legacy finale manager inactive", FinaleManager.Instance == null || !FinaleManager.Instance.gameObject.activeInHierarchy, "");
            if (c == null) yield break;
            yield return WaitReal(1.2f);
            Check("r7 town spawned from fixture", c.snap != null && c.snap.buildings.Count > 0,
                "snap=" + (c.snap != null ? c.snap.id : "null") + " buildings=" + (c.snap != null ? c.snap.buildings.Count : 0)
                + " source=" + c.snapshotDescriptor + " views=" + c.world.ActiveResidentViews);
            bool inputTest = R7Day10Mode.HasArg("-r7inputtest");
            bool pauseTested = false;
            bool shotA = false, shotB = false;
            int maxViews = 0, maxFx = 0;
            float startSpeed = c.speed;
            var dts = new List<float>();
            float deadline = Time.unscaledTime + Mathf.Clamp(1100f / Mathf.Max(0.25f, startSpeed), 60f, 1400f);
            while (Time.unscaledTime < deadline && !c.finished)
            {
                yield return null;
                dts.Add(Time.unscaledDeltaTime);
                if (c.world != null)
                {
                    maxViews = Math.Max(maxViews, c.world.ActiveResidentViews);
                    maxFx = Math.Max(maxFx, c.world.ActiveFxCount);
                }
                double now = c.sim != null ? c.sim.now : 0;
                if (!shotA && now >= 7.5) { shotA = true; yield return R7Shot(c, "r7_battle_a.png"); }
                if (!shotB && now >= 20.0) { shotB = true; yield return R7Shot(c, "r7_battle_b.png"); }
                if (inputTest && !pauseTested && now >= 7.0)
                {
                    pauseTested = true;
                    c.SetPaused(true);
                    long tick0 = c.sim.tick;
                    yield return WaitReal(0.5f);
                    Check("r7 pause freezes sim", c.sim.tick == tick0 && c.hud.PausedOverlayVisible,
                        "tick=" + tick0 + "->" + c.sim.tick + " overlay=" + c.hud.PausedOverlayVisible);
                    c.SetPaused(false);
                    c.SendMessage("OnApplicationFocus", false, SendMessageOptions.DontRequireReceiver);
                    yield return WaitReal(0.15f);
                    Check("r7 focus loss ignored with autopause off (scenario)", !c.paused && !c.autoPauseEnabled, "paused=" + c.paused + " autoPause=" + c.autoPauseEnabled);
                    c.SetPaused(false);
                    c.SetSpeed(2f);
                    yield return WaitReal(0.4f);
                    Check("r7 speed control", Mathf.Approximately(c.speed, 2f), "speed=" + c.speed);
                    c.SetSpeed(startSpeed);
                }
            }
            Check("r7 battle finished", c.finished && c.summary != null, "finished=" + c.finished + " outcome=" + (c.summary != null ? c.summary.outcome : "null") + " real=" + Math.Round(Time.realtimeSinceStartup - t0, 2));
            if (!c.finished) yield break;
            string outcome = c.summary.outcome;
            string ending = c.summary.ending;
            string expOutcome = R7Day10Mode.ArgValue("-r7Expect");
            string expEnding = R7Day10Mode.ArgValue("-r7ExpectEnding");
            string expTitle = R7Day10Mode.ArgValue("-r7ExpectTitle");
            if (!string.IsNullOrEmpty(expOutcome)) Check("r7 expected outcome", outcome == expOutcome, "got=" + outcome + " want=" + expOutcome);
            if (!string.IsNullOrEmpty(expEnding)) Check("r7 expected ending", ending == expEnding, "got=" + ending + " want=" + expEnding);
            var ev = new R7EndingView();
            yield return R7WaitEnding(c, ev);
            bool neutral = ev.neutral; Button retBtn = ev.retBtn; string title = ev.title, body = ev.body, stats = ev.stats, stats2 = ev.stats2;
            Check("r7 ending presented", !string.IsNullOrEmpty(title), "title=" + title + " outcome=" + outcome + " ending=" + ending);
            if (!string.IsNullOrEmpty(expTitle)) Check("r7 expected title", title == expTitle, "got=" + title + " want=" + expTitle);
            if (neutral)
            {
                Check("r7 neutral outcome kind", outcome == "empty" || outcome == "blocked" || outcome == "timeout", "outcome=" + outcome);
                Debug.Log("[R7Scenario] neutral title=" + title + " body=" + body.Replace("\n", "/"));
                yield return R7Shot(c, "r7_result_" + outcome + ".png");
            }
            else
            {
                string expKindTitle = R7EndingTitle(outcome == "victory" ? ending : "bad");
                Check("r7 story ending title matches", title == expKindTitle, "got=" + title + " want=" + expKindTitle + " outcome=" + outcome + " ending=" + ending);
                Check("r7 ending stats shown", !string.IsNullOrEmpty(stats) && stats.Contains("第 10 日") && !string.IsNullOrEmpty(stats2),
                    "left=[" + (stats ?? "").Replace("\n", "/") + "]");
                yield return R7Shot(c, "r7_ending_" + (outcome == "victory" ? ending : "bad") + ".png");
            }
            var report = R7BattleReportSummary(c, maxViews, maxFx);
            report["title"] = title; report["body"] = body; report["stats_left"] = stats; report["stats_right"] = stats2;
            report["neutral"] = neutral;
            report["frame_avg_ms"] = dts.Count > 0 ? Math.Round(Average(dts) * 1000.0, 2) : 0;
            report["max_resident_views"] = maxViews; report["max_fx"] = maxFx;
            R6Write("r7_scenario_battle.json", report);
            yield return WaitReal(0.4f);
            if (retBtn != null)
            {
                bool clicked = F9ClickButton(retBtn, "r7-return");
                if (!clicked) { retBtn.onClick.Invoke(); Debug.Log("[R7Scenario] return fallback onClick"); }
            }
            else
            {
                Button b = F9FindButtonByText("回到主菜单");
                if (b != null) { F9ClickButton(b, "r7-return-neutral"); }
                else Check("r7 return button visible", false);
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline", 20f);
            Check("r7 return to menu", SceneManager.GetActiveScene().name == "MainMenu_Waterline", "scene=" + SceneManager.GetActiveScene().name);
            Debug.Log("[R7Scenario] done elapsed=" + F9Rel(t0));
        }

        private static double Average(List<float> list)
        {
            if (list == null || list.Count == 0) return 0;
            double s = 0;
            for (int i = 0; i < list.Count; i++) s += list[i];
            return s / list.Count;
        }
    }
}
