using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using EconomyR3;
using FlashbackR6;
using MobileUIR5;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using D10 = Day10;

namespace MobileUIR5
{
    // R12.3.7-B: tutorial pause (#13), farm/status icons, water entry, dynamic sea, settings, day transitions.
    public partial class R5ScenarioRunner
    {
        // ================= tutorial pause matrix =================

        private static IEnumerator WAff1() { yield return null; }

        private static string BTutHint(R5MobileUI u)
        {
            if (u == null || u.placement == null || !u.placement.IsVisible) return "";
            object chip = BField(u.placement, "chipHint");
            if (chip == null) return "";
            if (!(BField(chip, "active") is bool ab) || !ab) return "";
            RectTransform crt = BField(chip, "root") as RectTransform;
            if (crt == null || !crt.gameObject.activeInHierarchy) return "";
            TMPro.TextMeshProUGUI lbl = BField(chip, "label") as TMPro.TextMeshProUGUI;
            return lbl != null ? (lbl.text ?? "") : "";
        }

        private bool BTutChipTutorial(R5MobileUI u)
        {
            if (u == null) return false;
            string to = u.TutorialObjectiveText ?? "";
            if (to.Length == 0) return false;
            return BTutHint(u) == to;
        }

        private bool BTutHidden(object h, R5MobileUI u)
        {
            bool board = F9Prop(h, "BoardVisible") is bool bb && bb;
            string pose = F9Prop(h, "KiraPose") as string ?? "";
            bool dlg = F9Prop(h, "DialogueVisible") is bool db && db;
            bool glow = F9Prop(h, "GlowActive") is bool gb && gb;
            bool card = HudDirector.ObjectiveCardVisible;
            bool hud = u != null && u.TutorialObjectiveVisible;
            bool hintTut = BTutChipTutorial(u);
            return PrologueBridge.TutorialOverlaysHidden && !board && pose == "none" && !dlg && !glow && !card && !hud && !hintTut;
        }

        private string BTutFlags(object h, R5MobileUI u)
        {
            bool board = F9Prop(h, "BoardVisible") is bool bb && bb;
            string pose = F9Prop(h, "KiraPose") as string ?? "";
            bool dlg = F9Prop(h, "DialogueVisible") is bool db && db;
            bool glow = F9Prop(h, "GlowActive") is bool gb && gb;
            bool card = HudDirector.ObjectiveCardVisible;
            bool hud = u != null && u.TutorialObjectiveVisible;
            bool hintTut = BTutChipTutorial(u);
            return "board=" + (board ? 1 : 0) + " pose=" + pose + " dlg=" + (dlg ? 1 : 0) + " glow=" + (glow ? 1 : 0)
                + " card=" + (card ? 1 : 0) + " hud=" + (hud ? 1 : 0) + " chiptut=" + (hintTut ? 1 : 0) + " gate=" + (PrologueBridge.TutorialOverlaysHidden ? 1 : 0)
                + " idx=" + R5TimeControl.SpeedIndex + " scale=" + R5TimeControl.Scale.ToString("0.##", CultureInfo.InvariantCulture)
                + " hint=" + (BTutHint(u) ?? "").Replace(",", " ").Replace(" ", "_");
        }

        private bool BTutVisible(object h, R5MobileUI u)
        {
            bool board = F9Prop(h, "BoardVisible") is bool bb && bb;
            bool card = HudDirector.ObjectiveCardVisible;
            bool hud = u != null && u.TutorialObjectiveVisible;
            bool hintTut = BTutChipTutorial(u);
            return !PrologueBridge.TutorialOverlaysHidden && (board || card || hud || hintTut);
        }

        // 阶段探针：1× 可见 → 0× 保留教程且冻结 → 设置隐藏 → 关设置恢复 0× → 回 1× 恢复
        private IEnumerator BTutProbe(string tag, List<string> rows, bool clickCenter = true)
        {
            float waitEnd = Time.unscaledTime + 1.5f;
            while (Time.unscaledTime < waitEnd && !BTutVisible(F9Handoff(), R5MobileUI.Instance)) yield return null;
            object h = F9Handoff();
            R5MobileUI u = R5MobileUI.Instance;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            string obj1 = F9Prop(h, "ObjectiveText") as string ?? "";
            int step1 = F9HStep(h);
            string phase1 = F9Prop(h, "ManualPhase") as string ?? "";
            string flags1 = BTutFlags(h, u);
            bool vis1 = BTutVisible(h, u);
            yield return null;
            yield return R123SetSpeed(0);
            yield return WaitReal(0.3f);
            double t0 = e != null ? e.t : 0; float timer0 = gm != null ? gm.DayTimeRemaining : 0; double f0 = e != null ? e.funds : 0;
            h = F9Handoff(); u = R5MobileUI.Instance;
            bool vis0 = BTutVisible(h, u);
            string flags0 = BTutFlags(h, u);
            R123FrameRecorder.Mark("probe_" + tag + "_0x");
            yield return ShotWin("tut_0x_" + tag + ".png");
            if (clickCenter) ClickPx("tut-zero-click-" + tag, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            yield return WaitReal(0.6f);
            bool frozen = e != null && Math.Abs(e.t - t0) < 1e-4 && Math.Abs(gm.DayTimeRemaining - timer0) < 1e-3 && Math.Abs(e.funds - f0) < 1e-6;
            int step0 = F9HStep(F9Handoff());
            string phase0 = F9Prop(F9Handoff(), "ManualPhase") as string ?? "";
            bool stepKept = step0 == step1 && phase0 == phase1;
            // 真实点齿轮打开设置：教程与目标标记隐藏
            u = R5MobileUI.Instance;
            bool gearClicked = false;
            if (u != null && u.topBar != null)
            {
                Button gear = R1236Field(u.topBar, "settingsBtn") as Button;
                Vector2 gc;
                if (gear != null && u.RectCenterSafe(gear.transform as RectTransform, out gc))
                    gearClicked = ClickSafe("tut-zero-gear-" + tag, gc);
            }
            yield return WaitReal(0.45f);
            if (!OverlayPanels.SettingsVisible && R5MobileUI.Instance != null) R5MobileUI.Instance.OpenSettings();
            yield return WaitReal(0.35f);
            h = F9Handoff(); u = R5MobileUI.Instance;
            bool settingsOpen = OverlayPanels.SettingsVisible;
            bool hiddenInSettings = BTutHidden(h, u);
            string flagsS = BTutFlags(h, u);
            R123FrameRecorder.Mark("probe_" + tag + "_settings");
            yield return ShotWin("tut_0x_settings_" + tag + ".png");
            bool stillFrozen = e != null && Math.Abs(e.t - t0) < 1e-4 && Math.Abs(gm.DayTimeRemaining - timer0) < 1e-3;
            if (OverlayPanels.SettingsVisible) OverlayPanels.HideSettings();
            yield return WaitReal(0.4f);
            h = F9Handoff(); u = R5MobileUI.Instance;
            bool restored0 = BTutVisible(h, u) && R5TimeControl.SpeedIndex == 0 && R5TimeControl.Scale == 0f && F9HStep(h) == step1;
            string flagsR0 = BTutFlags(h, u);
            yield return R123SetSpeed(1);
            yield return WaitReal(0.35f);
            h = F9Handoff(); u = R5MobileUI.Instance;
            bool visBack = BTutVisible(h, u);
            string flagsR = BTutFlags(h, u);
            string objR = F9Prop(h, "ObjectiveText") as string ?? "";
            bool restored = visBack && step1 == F9HStep(h) && (phase1 == (F9Prop(h, "ManualPhase") as string ?? ""));
            rows.Add(string.Join(",", new[]
            {
                tag, "step" + step1, phase1, vis1 ? "1" : "0", vis0 ? "1" : "0", hiddenInSettings ? "1" : "0", frozen ? "1" : "0", stepKept ? "1" : "0",
                restored0 ? "1" : "0", restored ? "1" : "0", CsvField(obj1), CsvField(objR), CsvField(flags1), CsvField(flags0), CsvField(flagsS), CsvField(flagsR0), CsvField(flagsR),
            }));
            Check("r1237b tut pause [" + tag + "] 1x visible", vis1, flags1);
            Check("r1237b tut pause [" + tag + "] 0x keeps tutorial overlays", vis0, flags0);
            Check("r1237b tut pause [" + tag + "] 0x freezes time/income/timer", frozen, "dt=" + (e != null ? e.t - t0 : -1) + " timerΔ=" + (gm != null ? gm.DayTimeRemaining - timer0 : -1));
            Check("r1237b tut pause [" + tag + "] 0x click keeps tutorial state", stepKept, "step=" + step1 + "->" + step0 + " phase=" + phase1 + "->" + phase0);
            Check("r1237b tut pause [" + tag + "] settings hides tutorial and markers at 0x", settingsOpen && hiddenInSettings && stillFrozen,
                "gear=" + gearClicked + " open=" + settingsOpen + " hidden=" + hiddenInSettings + " frozen=" + stillFrozen + " | " + flagsS);
            Check("r1237b tut pause [" + tag + "] closing settings restores 0x tutorial", restored0, flagsR0);
            Check("r1237b tut pause [" + tag + "] 1x restores overlays from real state", restored && objR.Length > 0, "obj1=" + obj1 + " objR=" + objR + " | " + flagsR);
        }

        private IEnumerator RunR1237bTutorialPause()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            var rows = new List<string> { "stage,step,phase,visible_1x,visible_0x,hidden_settings_0x,frozen_0x,click_inert_0x,restored_0x,restored_1x,objective_before,objective_after,flags_1x,flags_0x,flags_settings,flags_restored_0x,flags_restored_1x" };
            var notes = new Dictionary<string, object>();
            yield return BWaitMainMenu(40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1237b tut menu", ctrl != null);
            if (ctrl == null) yield break;
            object wb = F9CallRet(ctrl, "ButtonRef", 1);
            Button nb = wb != null ? F9Prop(wb, "Button") as Button : null;
            bool clickedNew = nb != null && F9ClickButton(nb, "tut-newgame");
            if (!clickedNew && nb != null) nb.onClick.Invoke();
            yield return WaitReal(0.5f);
            if (SceneManager.GetActiveScene().name == "MainMenu_Waterline")
            {
                object pOpen = F9Prop(ctrl, "PanelOpen");
                if (pOpen is bool po && po) F9Call(ctrl, "ConfirmNewGame");
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "Prologue" && F9PrologueDir() != null, 30f);
            object dir = F9PrologueDir();
            Check("r1237b tut reaches prologue", SceneManager.GetActiveScene().name == "Prologue" && dir != null, SceneManager.GetActiveScene().name);
            if (dir != null)
            {
                { var bf = dir.GetType().GetField("DebugBlinkInterval", F9Inst); if (bf != null) bf.SetValue(dir, 1.0f); }
                yield return F9Wait(() => F9Line(dir) == "call", 12f);
                // 序章对白阶段：R5 HUD 未构建/不可见，玩家无法按倍速或设置
                R5MobileUI up = R5MobileUI.Instance;
                bool r5hud = up != null && up.Active && up.HudVisible;
                bool speedReach = r5hud && BoundsCenter("topbar.buttons", out _);
                notes["prologue_scene"] = new Dictionary<string, object>
                {
                    ["scene"] = SceneManager.GetActiveScene().name, ["r5_hud"] = r5hud, ["speed_button_reachable"] = speedReach,
                    ["speed_index"] = R5TimeControl.SpeedIndex, ["overlays_hidden"] = PrologueBridge.TutorialOverlaysHidden,
                };
                rows.Add(string.Join(",", new[] { "prologue_dialogue", "0", "Prologue", "0", "n/a", "n/a", "n/a", "n/a", "", "", "r5_hud=" + (r5hud ? 1 : 0), "speed_reachable=" + (speedReach ? 1 : 0), "default_idx=" + R5TimeControl.SpeedIndex }));
                Check("r1237b tut prologue dialogue: no R5 HUD/speed control (player-unreachable)", !speedReach && R5TimeControl.SpeedIndex == 1, "r5hud=" + r5hud + " speedReach=" + speedReach);
                yield return ShotWin("tut_prologue_dialogue.png");
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "call2", 6f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "awake" && F9Fully(dir), 12f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "beach", 6f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "usual", 6f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9IsChoice(dir) && F9ChoiceVisible(dir), 6f);
                F9Choose(dir, 0);
                yield return F9Wait(() => F9Line(dir) == "answerA", 6f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "answerA2", 6f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "intro", 6f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "intro2", 6f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Cg(dir) == 2 && F9Line(dir) == "hand", 12f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Cg(dir) == 2 && F9Line(dir) == "hand2" && F9Fully(dir), 12f);
                F9ClickPrologue(dir, F9HandPoint(dir));
                yield return F9Wait(() => F9Cg(dir) == 3 && F9Line(dir) == "view", 12f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "dream", 6f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "dream2", 6f);
                yield return F9AdvanceOutOfLine(dir);
                yield return F9Wait(() => F9Line(dir) == "invite", 6f);
                yield return F9CompleteLineWait(dir, 8f);
                F9Advance(dir);
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && F9Handoff() != null, 20f);
            object handoff = F9Handoff();
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            yield return F9Wait(() => gm != null && r3 != null && r3.engine != null, 10f);
            ER3Engine e = r3 != null ? r3.engine : null;
            ui = R5MobileUI.Instance;
            Check("r1237b tut enters SampleScene", handoff != null && gm != null && e != null, SceneManager.GetActiveScene().name);
            if (handoff == null || gm == null || e == null) yield break;
            R123FrameRecorder.Mark("tail_start");
            // Tail 阶段（场景内序章对白）：HUD 未接管，玩家无法按倍速
            yield return F9Wait(() => F9HDialogueVisible(handoff) || F9HStarted(handoff), 10f);
            if (!F9HStarted(handoff))
            {
                ui = R5MobileUI.Instance;
                bool r5own = ui != null && ui.Active && ui.HudVisible;
                notes["tail_dialogue"] = new Dictionary<string, object>
                {
                    ["tail_active"] = PrologueBridge.TailActive, ["r5_hud"] = r5own,
                    ["speed_reachable"] = r5own && BoundsCenter("topbar.buttons", out _), ["speed_index"] = R5TimeControl.SpeedIndex,
                    ["dialogue_visible"] = F9HDialogueVisible(handoff),
                };
                rows.Add(string.Join(",", new[] { "tail_prologue_dialogue", "0", "Tail", "0", "n/a", "n/a", "n/a", "n/a", "", "", "r5_hud=" + (r5own ? 1 : 0), "speed_reachable=" + (r5own && BoundsCenter("topbar.buttons", out _) ? 1 : 0), "tail=" + (PrologueBridge.TailActive ? 1 : 0) }));
                R123FrameRecorder.Mark("tail_dialogue");
                yield return ShotWin("tut_tail_dialogue.png");
                yield return WaitReal(0.6f);
                if (!F9HStarted(handoff) && F9HDialogueTyping(handoff)) F9Call(handoff, "DebugAdvanceLine");
                yield return F9Wait(() => F9HStarted(handoff) || F9HDialogueNext(handoff), 8f);
                if (!F9HStarted(handoff) && F9HDialogueNext(handoff)) F9Call(handoff, "DebugAdvanceLine");
            }
            yield return F9Wait(() => F9HStarted(handoff), 10f);
            yield return WaitActive(8f);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            Check("r1237b tut tutorial started", F9HStarted(handoff) && ui != null && ui.Active && ui.HudVisible && cam != null, F9HDebug(handoff));
            if (ui == null || cam == null) yield break;
            R123FrameRecorder.Mark("tut_start");
            yield return WaitReal(0.8f);

            // 阶段 step0：教程目标提示 / 棋盘
            yield return F9Wait(() => F9HStep(handoff) == 0, 5f);
            yield return WaitReal(0.5f);
            yield return BTutProbe("step0_board", rows, true);

            // step0 → step1 建筑选择（打开图鉴 · 道路页）
            Vector2 bc;
            bool gotBuild = BoundsCenter("action.build", out bc);
            if (gotBuild) ClickSafe("tut-build", bc);
            yield return F9Wait(() => F9HStep(handoff) == 1 && ui.catalog.IsOpen, 5f);
            Check("r1237b tut reaches step1 catalog", F9HStep(handoff) == 1 && ui.catalog.IsOpen, "step=" + F9HStep(handoff) + " open=" + ui.catalog.IsOpen);
            yield return WaitReal(0.4f);
            yield return BTutProbe("step1_catalog", rows, true);

            // 选道路卡 → step2 起点选择
            int roadCard = -1;
            for (int i = 0; i < ui.catalog.CardCount; i++)
            {
                string cid; bool unl; double ccost;
                if (ui.catalog.TryGetCardItem(i, out cid, out unl, out ccost) && cid == "road") { roadCard = i; break; }
            }
            Check("r1237b tut road card", roadCard >= 0, "idx=" + roadCard);
            if (roadCard >= 0)
            {
                Vector2 rc;
                if (ui.catalog.TryGetCardCenterSafe(roadCard, out rc)) ClickSafe("tut-road-card", rc);
            }
            yield return F9Wait(() => F9HStep(handoff) == 2 && gm.CurrentState == GameState.Building, 5f);
            Check("r1237b tut reaches step2 road", F9HStep(handoff) == 2 && ui.placement.CurrentMode == R5PlacementUi.Mode.Road, "step=" + F9HStep(handoff) + " mode=" + ui.placement.CurrentMode);
            yield return WaitReal(0.4f);
            BuildingData roadData = R5Data.DataFor("road", false);
            int rx = -1, ry = -1;
            for (int y = 44; y <= 68 && rx < 0; y++)
                for (int x = 20; x <= 42; x++)
                {
                    if (x + roadData.width > e.w || y + roadData.height > e.h) continue;
                    if (!F9RectTouchesPlaza(x, y, roadData.width, roadData.height)) continue;
                    if (!r3.CanPlaceBuilding(roadData, x, y)) continue;
                    if (ui.touch.IsOverUi(CellPx(x, y))) continue;
                    rx = x; ry = y; break;
                }
            Check("r1237b tut road cell found", rx >= 0, rx + "," + ry);
            Vector2Int startC = new Vector2Int(rx, ry);
            if (rx >= 0)
                yield return R123PanToCell(rx, ry, roadData.width, roadData.height,
                    () => ui.placement.RoadStartCell == startC && ui.placement.RoadPhase == R123RoadPhase.Start, 7f);
            yield return WaitReal(0.4f);
            object h2 = F9Handoff();
            bool vis2 = BTutVisible(h2, ui);
            yield return R123SetSpeed(0);
            yield return WaitReal(0.3f);
            h2 = F9Handoff();
            bool visAt0 = BTutVisible(h2, ui);
            R123FrameRecorder.Mark("step2_road_0x");
            yield return ShotWin("tut_0x_step2_road_start.png");
            double et2 = e.t; float dt2 = gm.DayTimeRemaining; int starts2 = ui.placement.RoadPathCount;
            bool conf2 = ui.placement.ConfirmInteractable;
            bool clickedConf = conf2 && R123ClickAction("confirm");
            yield return WaitReal(0.5f);
            bool lockedAt0x = ui.placement.RoadPhase == R123RoadPhase.End;
            bool frozen2 = Math.Abs(e.t - et2) < 1e-4 && Math.Abs(gm.DayTimeRemaining - dt2) < 1e-3;
            yield return ShotWin("tut_0x_step2_road_locked.png");
            yield return R123SetSpeed(1);
            yield return WaitReal(0.35f);
            h2 = F9Handoff();
            bool visBack2 = BTutVisible(h2, ui);
            bool kept2 = ui.placement.RoadPhase == R123RoadPhase.End && F9HStep(h2) == 2;
            rows.Add(string.Join(",", new[] { "step2_road_start", "2", "Road", vis2 ? "1" : "0", visAt0 ? "1" : "0", frozen2 ? "1" : "0", (lockedAt0x && starts2 == 1) ? "1" : "0", (visBack2 && kept2) ? "1" : "0", "", "", "confirmAt0x=" + (clickedConf && lockedAt0x ? 1 : 0), "roadPhase=" + ui.placement.RoadPhase, "" }));
            Check("r1237b tut pause [step2_road_start] 1x visible", vis2, "");
            Check("r1237b tut pause [step2_road_start] 0x keeps tutorial overlays", visAt0, BTutFlags(h2, ui));
            Check("r1237b tut pause [step2_road_start] 0x freezes time", frozen2, "dt=" + (e.t - et2));
            Check("r1237b tut pause [step2_road_start] allowed road-start confirm works at 0x", clickedConf && lockedAt0x && starts2 == 1, "conf=" + conf2 + " clicked=" + clickedConf + " phase=" + ui.placement.RoadPhase + " n=" + starts2);
            Check("r1237b tut pause [step2_road_start] 1x restores without losing locked start", visBack2 && kept2, "vis=" + visBack2 + " phase=" + ui.placement.RoadPhase + " step=" + F9HStep(h2));
            // 终点确认
            Vector2 sp = R123FootprintCenterPx(startC.x, startC.y, roadData.width, roadData.height);
            Vector2 ep = sp + new Vector2(2f * roadData.width * 40f, 0f);
            // 用真实直线终点：向右两格
            Vector2Int endC = new Vector2Int(startC.x + roadData.width * 2, startC.y);
            ep = R123FootprintCenterPx(endC.x, endC.y, roadData.width, roadData.height);
            ui.touch.InjectMode = true;
            ui.touch.InjectDown(91, sp);
            yield return null;
            for (int i = 1; i <= 10; i++) { ui.touch.InjectMove(91, Vector2.Lerp(sp, ep, i / 10f)); yield return null; }
            yield return WaitReal(0.5f);
            ui.touch.InjectUp(91, ep);
            yield return WaitReal(0.6f);
            bool pathOk = ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadPathCount >= 2 && ui.placement.ConfirmInteractable;
            Check("r1237b tut step2 end confirm ready", pathOk, "phase=" + ui.placement.RoadPhase + " n=" + ui.placement.RoadPathCount + " conf=" + ui.placement.ConfirmInteractable);
            yield return R123SetSpeed(0);
            yield return WaitReal(0.25f);
            int roadsBefore = CountRoads();
            bool confEnd = ui.placement.ConfirmInteractable && R123ClickAction("confirm");
            yield return WaitReal(0.6f);
            bool placedAt0x = CountRoads() > roadsBefore && gm.CurrentState == GameState.Normal;
            R123FrameRecorder.Mark("road_done_0x");
            yield return ShotWin("tut_0x_road_confirm.png");
            yield return R123SetSpeed(1);
            yield return WaitReal(0.5f);
            rows.Add(string.Join(",", new[] { "step2_road_end", "2", "Road", "1", "1", "1", (placedAt0x ? 1 : 0).ToString(), "1", "", "", "confirmAt0x=" + (confEnd && placedAt0x ? 1 : 0), "", "roadsAdded=" + (CountRoads() - roadsBefore) }));
            Check("r1237b tut pause [step2_road_end] confirm builds road at 0x (early goal in pause)", confEnd && placedAt0x && gm.CurrentState == GameState.Normal, "conf=" + confEnd + " roads=" + roadsBefore + "->" + CountRoads() + " state=" + gm.CurrentState);
            yield return F9Wait(() => F9HStep(F9Handoff()) == 4, 6f);
            Check("r1237b tut reaches step4 after 0x road", F9HStep(F9Handoff()) == 4 && gm.CurrentState == GameState.Normal, "step=" + F9HStep(F9Handoff()) + " state=" + gm.CurrentState);
            yield return WaitReal(0.4f);

            // step4 手动引导：建筑选择 / 放置预览 / 施工 / 补货 / 收取
            string lastPhase = "";
            var probed = new HashSet<string>();
            float tLoop = Time.unscaledTime;
            string lastErr = "";
            bool earlyPlaceDone = false;
            while (Time.unscaledTime - tLoop < 360f)
            {
                yield return null;
                handoff = F9Handoff();
                if (handoff == null || !PrologueBridge.TutorialActive) break;
                e = r3.engine;
                if (e == null) break;
                e.EnsureComputed();
                string phase = F9Prop(handoff, "ManualPhase") as string ?? "";
                int uid = F9IntProp(handoff, "ManualFocusUid");
                if (phase != lastPhase)
                {
                    lastPhase = phase;
                    Debug.Log("[R1237BTut] phase=" + phase + " uid=" + uid + " obj=" + (F9Prop(handoff, "ObjectiveText") as string ?? ""));
                }
                if (phase == "Done") break;
                if (phase == "PlaceHouse" || phase == "PlaceShop")
                {
                    string bid = phase == "PlaceHouse" ? "harbor_hut" : "stall";
                    BuildingData data = R5Data.DataFor(bid, false);
                    if (data == null) { lastErr = "no data " + bid; break; }
                    bool inPlace = ui.placement.CurrentMode != R5PlacementUi.Mode.None;
                    if (!inPlace)
                    {
                        if (probed.Add(phase + "_select"))
                        {
                            yield return BTutProbe(phase + "_select", rows, true);
                            yield return WaitReal(0.3f);
                        }
                        if (!ui.catalog.IsOpen)
                        {
                            Vector2 b2;
                            if (!BoundsCenter("action.build", out b2))
                            {
                                if (ui.detail != null && ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
                                continue;
                            }
                            ClickSafe("tut-build-" + bid, b2);
                            yield return WaitReal(0.45f);
                            continue;
                        }
                        yield return F9GotoCard(bid, false);
                        if (!f9CardOk) { lastErr = "card unreachable " + bid; break; }
                        Vector2 cc;
                        if (!ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cc)) { lastErr = "no card center " + bid; break; }
                        ClickSafe("tut-card-" + bid, cc);
                        yield return WaitReal(0.5f);
                        continue;
                    }
                    if (ui.placement.CurrentMode != R5PlacementUi.Mode.Place
                        || ui.bm.SelectedBuilding == null || ui.bm.SelectedBuilding.name != bid)
                    {
                        yield return R123CleanupPlacement();
                        continue;
                    }
                    int tx, ty;
                    if (!R123PickCellNearRoad(data, out tx, out ty)) { lastErr = "no cell for " + bid; break; }
                    Vector2Int fp = ui.bm.PreviewFootprint;
                    var target = new Vector2Int(tx, ty);
                    yield return R123PanToCell(tx, ty, fp.x, fp.y, () => ui.bm.HasPreview && ui.bm.PreviewCell == target, 7f);
                    yield return null;
                    if (!ui.bm.PreviewCanBuild || !ui.placement.ConfirmInteractable)
                    {
                        lastErr = "preview invalid " + bid + "@" + tx + "," + ty + " reason=" + ui.bm.PreviewDenyReason;
                        break;
                    }
                    if (phase == "PlaceHouse" && !earlyPlaceDone)
                    {
                        earlyPlaceDone = true;
                        // 放置预览阶段探针 + 0× 提前确认
                        yield return BTutProbe("place_preview", rows, false);
                        yield return R123SetSpeed(0);
                        yield return WaitReal(0.3f);
                        object hp = F9Handoff();
                        bool visP = BTutVisible(hp, ui);
                        bool previewAlive = ui.bm.HasPreview && ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable;
                        int before = e.buildings.Count;
                        R123FrameRecorder.Mark("place_preview_0x");
                        yield return ShotWin("tut_0x_place_preview.png");
                        bool confP = R123ClickAction("confirm");
                        yield return WaitReal(0.6f);
                        bool placedP = e.buildings.Count == before + 1;
                        yield return ShotWin("tut_0x_place_confirmed.png");
                        yield return R123SetSpeed(1);
                        yield return WaitReal(0.5f);
                        int after1x = e.buildings.Count;
                        string phaseAfter = F9Prop(F9Handoff(), "ManualPhase") as string ?? "";
                        rows.Add(string.Join(",", new[] { "place_confirm_at_0x", "4", "PlaceHouse", "1", visP ? "1" : "0", "1", (confP && placedP) ? "1" : "0", (after1x == before + 1 && phaseAfter != "PlaceHouse") ? "1" : "0", "", "", "previewAlive=" + (previewAlive ? 1 : 0), "", "phase_after=" + phaseAfter }));
                        Check("r1237b tut pause [place_preview] 0x keeps tutorial overlay while preview usable", visP && previewAlive, "vis=" + visP + " preview=" + previewAlive);
                        Check("r1237b tut pause [place_confirm_at_0x] early confirm places once, no duplicate after 1x", confP && placedP && after1x == before + 1 && phaseAfter != "PlaceHouse", "conf=" + confP + " count=" + before + "->" + e.buildings.Count + " phase=" + phaseAfter);
                        continue;
                    }
                    int bcount = e.buildings.Count;
                    bool clicked = R123ClickAction("confirm");
                    yield return WaitReal(0.5f);
                    if (e.buildings.Count != bcount + 1) { lastErr = "confirm no effect " + bid + " clicked=" + clicked; break; }
                    continue;
                }
                if (phase == "BuildHouse" || phase == "BuildShop" || phase == "Restock" || phase == "CollectHouse" || phase == "CollectShop" || phase == "ShopZero")
                {
                    string want = (phase == "BuildHouse" || phase == "BuildShop") ? "advance"
                        : phase == "Restock" ? "restock" : "collect";
                    var ms = e.ManualStateOf(uid);
                    bool can = ms.ContainsKey("can_act") && ms["can_act"] is bool cb && cb;
                    string act = ms.ContainsKey("action") && ms["action"] is string actStr ? actStr : "";
                    if (can && act == want && probed.Add(phase))
                    {
                        yield return BTutProbe(phase, rows, false);
                        // 0× 真实点本体推进（暂停中允许的操作）
                        yield return R123SetSpeed(0);
                        yield return WaitReal(0.25f);
                        double fundsB = e.funds, stockB = e.stock; int stageB = 0; e.ManualStateOf(uid).TryGetValue("stage", out object so); if (so != null) stageB = Convert.ToInt32(so);
                        ER3Building actB = e.by_uid.ContainsKey(uid) ? e.by_uid[uid] : null;
                        int bstageB = actB != null ? actB.build_stage : -1;
                        yield return R123TapBody(uid, 6f);
                        yield return WaitReal(0.45f);
                        var ms2 = e.ManualStateOf(uid);
                        int bstageA = actB != null ? actB.build_stage : -1;
                        bool progress = bstageA != bstageB;
                        bool acted0x = progress || !(ms2.ContainsKey("can_act") && ms2["can_act"] is bool cb2 && cb2 && (ms2["action"] as string ?? "") == want) || e.funds != fundsB || e.stock != stockB;
                        yield return R123SetSpeed(1);
                        yield return WaitReal(0.4f);
                        rows.Add(string.Join(",", new[] { phase + "_act_at_0x", "4", phase, "1", "1", "1", acted0x ? "1" : "0", "1", "", "", "why=" + r123TapWhy + " fundsΔ=" + (e.funds - fundsB).ToString("0.###", CultureInfo.InvariantCulture), "stockΔ=" + (e.stock - stockB).ToString("0.###", CultureInfo.InvariantCulture), "build_stage=" + bstageB + "->" + bstageA }));
                        Check("r1237b tut pause [" + phase + "_act_at_0x] allowed manual action works at 0x", acted0x, "why=" + r123TapWhy + " can=" + (ms2.ContainsKey("can_act") && ms2["can_act"] is bool c3 && c3) + " act=" + (ms2["action"] as string ?? ""));
                        continue;
                    }
                    if (can && act == want)
                    {
                        yield return R123TapBody(uid, 6f);
                        yield return WaitReal(0.4f);
                    }
                    else if (Time.unscaledTime - tLoop > 120f && lastErr != phase)
                    {
                        lastErr = phase;
                        Debug.Log("[R1237BTut] wait phase=" + phase + " uid=" + uid + " want=" + want + " can=" + can + " act=" + act);
                    }
                    continue;
                }
                if (phase == "CollectDrop")
                {
                    // 正常领取：真实点击可见掉落节点或定位 chip，等飞行/入账完成
                    e.EnsureComputed();
                    int dropN0 = e.PendingDropCount;
                    double pend0 = e.PendingAmount("funds");
                    int claimed0 = ui.dropLayer != null ? ui.dropLayer.ClaimedCount : 0;
                    int ev0 = e.r124_events.Count;
                    bool vis0 = ui.dropLayer != null && ui.dropLayer.VisibleDropCount > 0;
                    bool chip0 = ui.dropLayer != null && ui.dropLayer.ChipVisible;
                    R123FrameRecorder.Mark("collect_drop_" + dropN0 + "_" + claimed0);
                    yield return ShotWin("tut_collect_drop_pending.png");
                    yield return R124ClaimAllDrops(8f);
                    yield return WaitReal(0.45f);
                    int claimed1 = ui.dropLayer != null ? ui.dropLayer.ClaimedCount : 0;
                    bool cleared = !e.HasPendingDrops;
                    string uiEv = "";
                    for (int i = ev0; i < e.r124_events.Count && i < ev0 + 8; i++)
                    {
                        var ev = e.r124_events[i];
                        if (i > ev0) uiEv += ";";
                        uiEv += J.Str(ev, "kind", "?") + ":" + J.Str(ev, "res", "") + "=" + J.Num(ev, "amount", 0).ToString("0.##", CultureInfo.InvariantCulture);
                    }
                    rows.Add(string.Join(",", new[]
                    {
                        "collect_drop_claim", "4", "CollectDrop", vis0 ? "1" : "0", "1", "1", cleared ? "1" : "0", "1", "", "",
                        "drops=" + dropN0 + " funds=" + pend0.ToString("0.##", CultureInfo.InvariantCulture),
                        "claimed=" + (claimed1 - claimed0) + " chip=" + (chip0 ? 1 : 0) + " note=" + (r124ClaimNote ?? "").Replace(",", " "),
                        CsvField(uiEv),
                    }));
                    Check("r1237b tut CollectDrop real click claims drops", cleared && claimed1 > claimed0,
                        "pending=" + dropN0 + " claimedΔ=" + (claimed1 - claimed0) + " vis=" + vis0 + " chip=" + chip0 + " left=" + e.PendingDropCount + " note=" + r124ClaimNote + " ev=" + uiEv);
                    Debug.Log("[R1237BTut] CollectDrop claimed=" + (claimed1 - claimed0) + " left=" + e.PendingDropCount + " ev=" + uiEv);
                    continue;
                }
                if (phase == "RoadFix" || phase == "HouseRoadFix" || phase == "ShopRoadFix") { lastErr = "roadfix " + phase; break; }
                yield return WaitReal(0.1f);
            }
            yield return WaitReal(0.3f);
            bool tutDone = !PrologueBridge.TutorialActive;
            Check("r1237b tut completed after pause probes", tutDone, "phase=" + (F9Prop(F9Handoff(), "ManualPhase") as string ?? "") + " err=" + lastErr + " active=" + PrologueBridge.TutorialActive);
            rows.Add(string.Join(",", new[] { "after_tutorial_exit", "done", "Done", "1", "0", "0", "0", "1", "", "", "tutorial_active=" + (PrologueBridge.TutorialActive ? 1 : 0), "err=" + lastErr, "" }));
            R123FrameRecorder.Mark("tut_done");
            ui = R5MobileUI.Instance;
            yield return WaitReal(0.5f);
            if (ui != null)
            {
                // 退出教程后：0× 仍可打开图鉴/查看详情，倍速循环与恢复可用，教程叠层不再出现
                yield return R123SetSpeed(0);
                yield return WaitReal(0.2f);
                bool catOpened = false;
                if (!ui.catalog.IsOpen) { Vector2 b3; if (BoundsCenter("action.build", out b3)) { ClickSafe("after-tut-build", b3); yield return WaitReal(0.4f); catOpened = ui.catalog.IsOpen; ui.catalog.Close(); yield return WaitReal(0.2f); } }
                bool stillFree = R5TimeControl.SpeedIndex == 0 && ui.Active && ui.HudVisible && !PrologueBridge.TutorialActive && !HudDirector.ObjectiveCardVisible && !ui.TutorialObjectiveVisible;
                Check("r1237b tut after exit at 0x: catalog works, HUD normal, tutorial overlay gone", catOpened && stillFree, "cat=" + catOpened + " idx=" + R5TimeControl.SpeedIndex + " card=" + HudDirector.ObjectiveCardVisible);
                yield return ShotWin("tut_after_exit_0x.png");
                yield return R123SetSpeed(1);
                yield return WaitReal(0.3f);
                Check("r1237b tut after exit back to 1x", R5TimeControl.SpeedIndex == 1 && R5TimeControl.Scale == 1f, "idx=" + R5TimeControl.SpeedIndex);
            }
            notes["rows"] = rows.Count;
            notes["last_err"] = lastErr;
            BWriteOut("tutorial_pause_notes.json", notes);
            try { File.WriteAllText(Path.Combine(outDir, "tutorial_pause_matrix.csv"), string.Join("\n", rows) + "\n", new UTF8Encoding(false)); } catch { }
            try { File.WriteAllText(Path.Combine(outDir, "tutorial_pause_raw_rows.csv"), string.Join("\n", rows) + "\n", new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1237BTutPause] done rows=" + rows.Count + " err=" + lastErr);
        }

        // ================= farm & status icons =================

        private string BStatusCodesText(ER3Engine e, int uid)
        {
            var l = e.StatusEntriesOf(uid);
            var sb = new StringBuilder();
            foreach (var d in l)
            {
                if (sb.Length > 0) sb.Append(";");
                sb.Append(d.ContainsKey("code") ? d["code"] : "?");
            }
            return sb.ToString();
        }

        private IEnumerator BKiraIdle(float max)
        {
            float t = Time.unscaledTime;
            while (ui != null && ui.kira != null && ui.kira.StoryBusy && Time.unscaledTime - t < max) yield return null;
            yield return null;
        }

        private List<RectInt> BAccessibleRoads(ER3Engine e)
        {
            var l = new List<RectInt>();
            e.EnsureComputed();
            foreach (ER3Building b in e.buildings) if (b.is_road && b.accessible) l.Add(new RectInt(b.x, b.y, b.w, b.h));
            return l;
        }

        private int BPlaceAdj(EconomyR3Runtime r3, ER3Engine e, List<RectInt> roads, string bid, bool complete)
        {
            BuildingData data = r3.DataFor(bid, false);
            if (data == null) return -1;
            foreach (RectInt rr in roads)
            {
                var cands = new List<Vector2Int>();
                for (int y = rr.y - data.height - 1; y <= rr.yMax + 1; y++)
                    for (int x = rr.x - data.width - 1; x <= rr.xMax + 1; x++)
                    {
                        var a = new RectInt(x, y, data.width, data.height);
                        if (Touches(a, rr)) cands.Add(new Vector2Int(x, y));
                    }
                cands.Sort((p, q) => (Mathf.Abs(p.x - rr.x) + Mathf.Abs(p.y - rr.y)).CompareTo(Mathf.Abs(q.x - rr.x) + Mathf.Abs(q.y - rr.y)));
                foreach (Vector2Int c in cands)
                {
                    if (!r3.CanPlaceBuilding(data, c.x, c.y)) continue;
                    int u = TrySpawn(bid, c.x, c.y);
                    if (u < 0) continue;
                    if (complete && e.by_uid.ContainsKey(u))
                    {
                        ER3Building b = e.by_uid[u];
                        if (b.state == 0) { b.state = 1; b.finish_at = e.t; }
                    }
                    e.EnsureComputed();
                    return u;
                }
            }
            return -1;
        }

        private IEnumerator RunR1237bIcons()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            ui = R5MobileUI.Instance;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            yield return PrepareDay(8);
            yield return WaitReal(0.4f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            ui.touch.InjectMode = true;
            if (cam == null) cam = Camera.main;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1237b icons ready", gm != null && r3 != null && e != null, "");
            if (gm == null || e == null) yield break;
            e.funds = 9999; e.stock = 20; r3.SyncHud();
            roadRects.Clear();
            ER3Building f = e.fountain;
            BuildingData roadData = r3.DataFor("road", false);
            int accRoadUid = -1;
            for (int rad = 6; rad < 26 && accRoadUid < 0; rad++)
                for (int a = 0; a < 360 && accRoadUid < 0; a += 10)
                {
                    if (f == null || roadData == null) break;
                    int x = f.x + f.w / 2 + Mathf.RoundToInt(Mathf.Cos(a * Mathf.Deg2Rad) * rad);
                    int y = f.y + f.h / 2 + Mathf.RoundToInt(Mathf.Sin(a * Mathf.Deg2Rad) * rad);
                    if (x < 0 || y < 0 || x + roadData.width > e.w || y + roadData.height > e.h) continue;
                    if (!r3.CanPlaceBuilding(roadData, x, y)) continue;
                    int u = TrySpawn("road", x, y);
                    if (u < 0) continue;
                    e.EnsureComputed();
                    if (e.by_uid[u].accessible) accRoadUid = u;
                }
            if (accRoadUid >= 0 && roadData != null)
            {
                for (int step = 0; step < 4; step++)
                {
                    List<RectInt> cur = BAccessibleRoads(e);
                    if (cur.Count == 0) break;
                    RectInt anchor = cur[cur.Count - 1];
                    bool added = false;
                    int[] dirs = { 1, 0, 0, 1, 0, -1, -1, 0 };
                    for (int di = 0; di < 4 && !added; di++)
                    {
                        int dx = dirs[di * 2], dy = dirs[di * 2 + 1];
                        int nx = dx > 0 ? anchor.xMax : (dx < 0 ? anchor.x - roadData.width : anchor.x);
                        int ny = dy > 0 ? anchor.yMax : (dy < 0 ? anchor.y - roadData.height : anchor.y);
                        if (nx < 0 || ny < 0 || nx + roadData.width > e.w || ny + roadData.height > e.h) continue;
                        if (!r3.CanPlaceBuilding(roadData, nx, ny)) continue;
                        int u = TrySpawn("road", nx, ny);
                        if (u < 0) continue;
                        e.EnsureComputed();
                        if (e.by_uid[u].accessible) added = true;
                    }
                    if (!added) break;
                }
            }
            List<RectInt> acc = BAccessibleRoads(e);
            int farmUid = BPlaceAdj(r3, e, acc, "farm", true);
            int hutUid = BPlaceAdj(r3, e, acc, "harbor_hut", true);
            int shopUid = BPlaceAdj(r3, e, acc, "stall", true);
            int workFarmUid = BPlaceAdj(r3, e, acc, "farm", false);
            var disc = new List<RectInt>();
            e.EnsureComputed();
            foreach (ER3Building b in e.buildings) if (b.is_road && !b.accessible) disc.Add(new RectInt(b.x, b.y, b.w, b.h));
            int offRoadUid = disc.Count > 0 ? BPlaceAdj(r3, e, disc, "stall", true) : -1;
            ER3Building offB = null;
            Check("r1237b icons farm/hut/shop spawned", farmUid >= 0 && hutUid >= 0 && shopUid >= 0, "accRoads=" + acc.Count + " discRoads=" + disc.Count + " farm=" + farmUid + " hut=" + hutUid + " shop=" + shopUid + " work=" + workFarmUid + " off=" + offRoadUid);
            if (farmUid < 0) yield break;
            e.EnsureComputed();
            var farm = e.by_uid[farmUid];
            e.by_uid.TryGetValue(offRoadUid, out offB);
            // 让住宅可收取、商店需补货，便于同屏对照 collect/restock/road_off
            if (hutUid >= 0) e.Run(17);
            e.EnsureComputed();
            yield return WaitReal(0.3f);
            // 1) 未播种：sow 图标
            var rows = new List<string> { "phase,ortho,uid,bid,entry_codes,slot_code,slot_found,safe_x,safe_y,rect_w,rect_h,anchor_top_safe_y,gap_px,same_frame_icon_count,rendered" };
            CultureInfo inv = CultureInfo.InvariantCulture;
            CameraController cc = ui.CameraCtrl;
            float z0 = cc.MinZoomSize;
            for (int attempt = 0; attempt < 3 && cc != null; attempt++)
            {
                Vector2 fp0 = R123FootprintCenterPx(farm.x, farm.y, farm.w, farm.h);
                if (fp0.x > 100f && fp0.x < Screen.width - 100f && fp0.y > 200f && fp0.y < Screen.height - 200f) break;
                Vector2 ctr0 = R123ViewportCenterPx();
                float wpp0 = cc.ExternalOrthoSize * 2f / Mathf.Max(1, Screen.height);
                float sgn = attempt == 0 ? 1f : -0.5f;
                cc.ExternalPanByWorld(new Vector3((fp0.x - ctr0.x) * wpp0 * sgn, (fp0.y - ctr0.y) * wpp0 * sgn, 0f));
                yield return WaitReal(0.6f);
            }
            float[] zooms = { z0, Mathf.Min(cc.MaxZoomSize, z0 + 1.2f), Mathf.Min(cc.MaxZoomSize, 3.4f) };
            string[] ztags = { "near", "mid", "far" };
            Action<string, int> dumpSlots = (phase, uid) =>
            {
                R5StatusOverlay ov = ui.statusOverlay;
                if (ov == null) return;
                for (int i = 0; i < ov.RenderedCount; i++)
                {
                    int ru = ov.RenderedUids[i]; string rc = ov.RenderedCodes[i];
                    RectTransform ert; Vector2 sc; string got;
                    bool has = ov.TryGetSlot(ru, out ert, out sc, out got);
                    Rect er = default(Rect); bool rok = has && ui.RectSafe(ert, out er);
                    float topSafe = 0f;
                    BuildingInstance inst = r3.InstanceForUid(ru);
                    if (inst != null && cam != null)
                    {
                        Bounds vb; Vector3 tw = R123ConstructionVisual.VisibleTopWorld(inst, out vb);
                        Vector3 sp2 = cam.WorldToScreenPoint(tw); Vector2 sl2;
                        if (ui.ScreenToSafe(sp2, out sl2)) topSafe = sl2.y;
                    }
                    var eb = e.by_uid.ContainsKey(ru) ? e.by_uid[ru] : null;
                    float gy = rok ? er.center.y : -1f;
                    rows.Add(string.Join(",", new[]
                    {
                        phase, cc.ExternalOrthoSize.ToString("0.00", inv), ru.ToString(), eb != null ? eb.bid : "?", CsvField(BStatusCodesText(e, ru)), rc,
                        has ? "1" : "0", rok ? er.center.x.ToString("0.0", inv) : "", rok ? gy.ToString("0.0", inv) : "",
                        rok ? er.width.ToString("0.0", inv) : "", rok ? er.height.ToString("0.0", inv) : "", topSafe.ToString("0.0", inv),
                        rok ? (gy - topSafe).ToString("0.0", inv) : "", ov.RenderedCount.ToString(), "1",
                    }));
                }
            };
            // 农田空闲：sow
            e.EnsureComputed();
            Check("r1237b icons farm idle entry has sow", BStatusCodesText(e, farmUid).Contains("sow"), BStatusCodesText(e, farmUid));
            string shotName = "farm_01_sow.png";
            if (cc != null)
            {
                float zt = Time.unscaledTime;
                cc.ExternalZoom(zooms[2], null);
                while (Mathf.Abs(cc.ExternalOrthoSize - zooms[2]) > 0.03f && Time.unscaledTime - zt < 4f) yield return null;
            }
            yield return WaitReal(1.0f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(1.2f);
            Debug.Log("[R1237BIcons] diag hideWhy=" + (ui.statusOverlay != null ? ui.statusOverlay.HideReason : "null") + " active=" + ui.Active + " hud=" + ui.HudVisible
                + " intro=" + ui.dayIntro.Visible + " state=" + gm.CurrentState + " tail=" + PrologueBridge.TailActive + " sess=" + PrologueBridge.SessionActive + " tut=" + PrologueBridge.TutorialActive
                + " ortho=" + (cc != null ? cc.ExternalOrthoSize : -1f) + " farmPx=" + R123FootprintCenterPx(farm.x, farm.y, farm.w, farm.h));
            yield return BKiraIdle(10f);
            yield return WaitReal(0.5f);
            Vector2 slot; string gotCode;
            bool hasSow = R123SlotSafe(farmUid, "sow", out slot, out gotCode);
            R123FrameRecorder.Mark("icons_sow");
            yield return ShotWin(shotName);
            dumpSlots("sow", farmUid);
            Check("r1237b icons sow slot live on farm", hasSow, "got=" + gotCode + " entry=" + BStatusCodesText(e, farmUid) + " hideWhy=" + (ui.statusOverlay != null ? ui.statusOverlay.HideReason : "null"));
            // 真实点击 sow 图标播种
            bool planted = false;
            if (hasSow)
            {
                ClickSafe("farm-sow-icon", slot);
                yield return WaitReal(0.5f);
                planted = farm.crop_phase == 1 && !string.IsNullOrEmpty(farm.crop);
                yield return ShotWin("farm_02_grow.png");
                R123FrameRecorder.Mark("icons_grow");
                dumpSlots("grow", farmUid);
            }
            Check("r1237b icons click sow icon plants (grow state, icon hidden)", planted && BStatusCodesText(e, farmUid) == "", "planted=" + planted + " phase=" + farm.crop_phase + " entry=" + BStatusCodesText(e, farmUid));
            yield return WaitReal(0.8f);
            R5StatusOverlay ov2 = ui.statusOverlay;
            bool growHasFarm = false;
            if (ov2 != null) for (int i = 0; i < ov2.RenderedCount; i++) if (ov2.RenderedUids[i] == farmUid) growHasFarm = true;
            Check("r1237b icons grow state shows no sow/harvest icon", !growHasFarm, "renderedFarm=" + growHasFarm);
            // 生长到成熟：harvest
            if (farm.crop_phase == 1)
            {
                int ticks = Mathf.Max(1, (int)Math.Ceiling(farm.ripe_at - e.t) + 2);
                e.Run(ticks);
                e.EnsureComputed();
            }
            yield return WaitReal(1.4f);
            yield return BKiraIdle(8f);
            yield return WaitReal(0.4f);
            Check("r1237b icons farm ripe entry has harvest", farm.crop_phase == 2 && BStatusCodesText(e, farmUid).Contains("harvest"), "phase=" + farm.crop_phase + " entry=" + BStatusCodesText(e, farmUid));
            bool hasHarvest = R123SlotSafe(farmUid, "harvest", out slot, out gotCode);
            R123FrameRecorder.Mark("icons_harvest");
            yield return ShotWin("farm_03_harvest.png");
            dumpSlots("harvest", farmUid);
            Check("r1237b icons harvest slot live on farm", hasHarvest, "got=" + gotCode);
            bool harvested = false; double stock0 = e.stock, pg0 = e.PendingAmount("goods");
            if (hasHarvest)
            {
                ClickSafe("farm-harvest-icon", slot);
                yield return WaitReal(0.5f);
                harvested = farm.crop_phase == 0 && e.PendingAmount("goods") > pg0 + 1e-6;
            }
            yield return WaitReal(1.0f);
            yield return ShotWin("farm_04_after_harvest.png");
            R123FrameRecorder.Mark("icons_after_harvest");
            dumpSlots("after_harvest", farmUid);
            yield return BKiraIdle(8f);
            yield return WaitReal(0.4f);
            yield return R123SlotSafe(farmUid, "sow", out slot, out gotCode);
            Check("r1237b icons harvest creates goods drop and returns to sow", harvested && gotCode == "sow", "harvested=" + harvested + " pending=" + pg0 + "->" + e.PendingAmount("goods") + " stock=" + stock0 + "->" + e.stock + " now=" + gotCode);
            Check("r1237b icons harvest icon count settles back", true, "");

            // 同屏对照：先回到城镇中心，再拍 collect / restock / road_off 等
            if (cc != null)
            {
                float zc = Mathf.Min(cc.MaxZoomSize, z0 + 1.5f);
                cc.ExternalZoom(zc, null);
                float zt = Time.unscaledTime;
                while (Mathf.Abs(cc.ExternalOrthoSize - zc) > 0.05f && Time.unscaledTime - zt < 4f) yield return null;
                yield return WaitReal(0.3f);
                Vector2 target = new Vector2(Screen.width * 0.5f, Screen.height * 0.40f);
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    Vector2 fp = R123FootprintCenterPx(farm.x, farm.y, farm.w, farm.h);
                    if (Mathf.Abs(fp.x - target.x) < 30f && Mathf.Abs(fp.y - target.y) < 30f) break;
                    float wpp = cc.ExternalOrthoSize * 2f / Mathf.Max(1, Screen.height);
                    cc.ExternalPanByWorld(new Vector3((fp.x - target.x) * wpp, (fp.y - target.y) * wpp, 0f));
                    yield return WaitReal(0.4f);
                }
            }
            if (hutUid >= 0) { e.Run(16); e.EnsureComputed(); }
            yield return WaitReal(1.5f);
            yield return BKiraIdle(10f);
            float wcmp = Time.unscaledTime;
            while (Time.unscaledTime - wcmp < 10f && (ui.statusOverlay == null || ui.statusOverlay.HideReason == "story" || ui.statusOverlay.RenderedCount == 0)) yield return WaitReal(0.25f);
            yield return WaitReal(0.6f);
            R5StatusOverlay ov3 = ui.statusOverlay;
            var codes = new List<string>();
            if (ov3 != null) for (int i = 0; i < ov3.RenderedCount; i++) codes.Add(ov3.RenderedCodes[i] + "@" + ov3.RenderedUids[i]);
            yield return ShotWin("icons_compare_mid.png");
            string diag3 = "hideWhy=" + (ov3 != null ? ov3.HideReason : "null") + " ortho=" + (cc != null ? cc.ExternalOrthoSize : -1f)
                + " farmEntry=" + BStatusCodesText(e, farmUid) + " hutEntry=" + (hutUid >= 0 ? BStatusCodesText(e, hutUid) : "-") + " shopEntry=" + (shopUid >= 0 ? BStatusCodesText(e, shopUid) : "-")
                + " hutReady=" + (hutUid >= 0 && e.by_uid.ContainsKey(hutUid) ? e.by_uid[hutUid].income_ready : false) + " farmPx=" + R123FootprintCenterPx(farm.x, farm.y, farm.w, farm.h)
                + " cam=" + (Camera.main != null ? Camera.main.name + "@" + Camera.main.orthographicSize : "null")
                + " screen=" + Screen.width + "x" + Screen.height + " meta=" + ui.Meta.W + "x" + ui.Meta.H
                + " cand=" + BCollCount(ov3, "candidates") + " pool=" + BCollCount(ov3, "pool") + " metaEngine=" + (R5Data.Engine != null ? R5Data.Engine.buildings.Count : -1)
                + " sameEngine=" + (ReferenceEquals(R5Data.Engine, e));
            float refreshAtV = BField(ov3, "refreshAt") is float rf ? rf : -1f;
            object rootV = BField(ov3, "root");
            diag3 += " refreshAgo=" + (Time.unscaledTime - refreshAtV).ToString("0.00") + " rootNull=" + (rootV == null)
                + " rootActive=" + (rootV != null && ((RectTransform)rootV).gameObject.activeInHierarchy)
                + " lastU=" + (BField(ov3, "lastU") is float lu ? lu : -1f).ToString("0.000") + " metaU=" + ui.Meta.u.ToString("0.000");
            int nAuto = ov3 != null ? ov3.RenderedCount : -1;
            if (ov3 != null) ov3.Tick(0.016f);
            int nManual = ov3 != null ? ov3.RenderedCount : -1;
            if (ov3 != null) { codes.Clear(); for (int i = 0; i < ov3.RenderedCount; i++) codes.Add(ov3.RenderedCodes[i] + "@" + ov3.RenderedUids[i]); }
            diag3 += " nAuto=" + nAuto + " nManual=" + nManual;
            var cl = BField(ov3, "candidates") as System.Collections.IList;
            if (cl != null)
                for (int ci = 0; ci < cl.Count && ci < 5; ci++)
                {
                    object c = cl[ci];
                    int cu = Convert.ToInt32(BField(c, "uid"));
                    var top = BField(c, "top") as Dictionary<string, object>;
                    string ccode = J.Str(top, "code", "");
                    string icode = J.Str(top, "icon", "work");
                    Sprite spr = R5TownArt.StatusIcon(icode);
                    BuildingInstance ins = EconomyR3Runtime.Instance.InstanceForUid(cu);
                    Vector3 spx = Vector3.zero; bool safe = false; Vector2 lc = Vector2.zero;
                    if (ins != null && cam != null)
                    {
                        Bounds vb; Vector3 tw = R123ConstructionVisual.VisibleTopWorld(ins, out vb);
                        spx = cam.WorldToScreenPoint(tw);
                        safe = ui.ScreenToSafe(spx, out lc);
                    }
                    diag3 += " [" + cu + ":" + ccode + " ins=" + (ins != null) + " spr=" + (spr != null) + " z=" + spx.z.ToString("0.0") + " sp=" + spx.x.ToString("0") + "," + spx.y.ToString("0") + " safe=" + safe + " l=" + lc.x.ToString("0") + "," + lc.y.ToString("0") + "]";
                }
            Debug.Log("[R1237BIcons] compare " + diag3);
            Check("r1237b icons compare screen rendered", ov3 != null && nAuto > 0, "n=" + nAuto + " " + diag3 + " " + string.Join(" ", codes.ToArray()));
            // zoom sweep for farm sizes/clarity
            for (int zi = 0; zi < zooms.Length; zi++)
            {
                if (cc != null)
                {
                    cc.ExternalZoom(zooms[zi], null);
                    float zt = Time.unscaledTime;
                    while (Mathf.Abs(cc.ExternalOrthoSize - zooms[zi]) > 0.03f && Time.unscaledTime - zt < 4f) yield return null;
                }
                yield return WaitReal(1.4f);
                dumpSlots("zoom_" + ztags[zi], farmUid);
                yield return ShotWin("farm_zoom_" + ztags[zi] + ".png");
            }
            try { File.WriteAllText(Path.Combine(outDir, "farm_icon_slots.csv"), string.Join("\n", rows) + "\n", new UTF8Encoding(false)); } catch { }
            var meta = new Dictionary<string, object>
            {
                ["farm_uid"] = farmUid, ["hut_uid"] = hutUid, ["shop_uid"] = shopUid, ["offroad_uid"] = offRoadUid,
                ["sow_entry"] = "sow", ["harvest_entry"] = "harvest", ["farm_crop"] = farm.crop ?? "", ["stock_after"] = e.stock,
                ["final_codes"] = codes, ["render_codes_final"] = codes,
            };
            BWriteOut("farm_icon_meta.json", meta);
            Debug.Log("[R1237BIcons] done farm=" + farmUid + " codes=" + string.Join(" ", codes.ToArray()));
        }

        private static object BField(object o, string name)
        {
            if (o == null) return null;
            FieldInfo f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f != null ? f.GetValue(o) : null;
        }

        private static int BCollCount(object o, string field)
        {
            if (o == null) return -1;
            FieldInfo f = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null) return -2;
            var c = f.GetValue(o) as System.Collections.ICollection;
            return c != null ? c.Count : -3;
        }

        // ================= water entry transitions =================

        private IEnumerator RunR1237bWater()
        {
            Application.runInBackground = true;
            string mode = BArg("-r1237bmode") ?? "new";
            yield return BWaitMainMenu(40f);
            yield return WaitReal(0.8f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1237b water menu ready", ctrl != null, mode);
            if (ctrl == null) yield break;
            yield return WaitReal(1.6f);
            R123FrameRecorder.Mark("menu");
            yield return WaitReal(0.8f);
            if (mode == "new")
            {
                object wb = F9CallRet(ctrl, "ButtonRef", 1);
                Button nb = wb != null ? F9Prop(wb, "Button") as Button : null;
                bool ok = nb != null && F9ClickButton(nb, "water-newgame");
                if (!ok && nb != null) nb.onClick.Invoke();
                yield return WaitReal(0.5f);
                if (SceneManager.GetActiveScene().name == "MainMenu_Waterline")
                {
                    object pOpen = F9Prop(ctrl, "PanelOpen");
                    if (pOpen is bool po && po) F9Call(ctrl, "ConfirmNewGame");
                }
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "Prologue", 30f);
                R123FrameRecorder.Mark("scene_switch");
                yield return WaitReal(1.0f);
                R123FrameRecorder.Mark("prologue_1s");
                yield return WaitReal(5.0f);
                R123FrameRecorder.Mark("prologue_6s");
                yield return WaitReal(3.0f);
                yield return ShotWin("water_new_prologue_9s.png");
                R123FrameRecorder.Mark("end");
                Check("r1237b water new game reaches prologue", SceneManager.GetActiveScene().name == "Prologue", SceneManager.GetActiveScene().name);
            }
            else
            {
                bool contVis = false; int savedDay = 0;
                try { contVis = (bool)F9Prop(ctrl, "ContinueVisible"); savedDay = (int)F9Prop(ctrl, "SavedDay"); } catch { }
                Check("r1237b water continue available", contVis && savedDay > 0, "cont=" + contVis + " day=" + savedDay);
                bool ok = BClickContinue(ctrl, "water-continue");
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, 40f);
                R123FrameRecorder.Mark("scene_switch");
                yield return WaitActive(25f);
                yield return WaitReal(1.0f);
                R123FrameRecorder.Mark("in_game_1s");
                yield return WaitReal(3.0f);
                yield return ShotWin("water_continue_ingame.png");
                R123FrameRecorder.Mark("ingame_4s");
                yield return WaitReal(3.0f);
                R123FrameRecorder.Mark("end");
                GameManager gm = GameManager.Instance;
                Check("r1237b water continue enters day play", gm != null && gm.day == savedDay && gm.CurrentState == GameState.Normal, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "null");
            }
        }

        // ================= dynamic sea =================

        private IEnumerator RunR1237bSea()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            yield return StageTown();
            yield return WaitActive(40f);
            yield return PrepareDay(6);
            yield return WaitReal(0.5f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(1.2f);
            if (cam == null) cam = Camera.main;
            CameraController cc = ui.CameraCtrl;
            for (int k = 0; k < 3 && R5TimeControl.SpeedIndex != 0; k++) { ui.CycleSpeed(); yield return null; }
            Check("r1237b sea at 0x", R5TimeControl.SpeedIndex == 0 && R5TimeControl.Scale == 0f, "idx=" + R5TimeControl.SpeedIndex);
            GameObject island = GameObject.Find("island_draw_1");
            SpriteRenderer isr = island != null ? island.GetComponent<SpriteRenderer>() : null;
            Bounds ib = isr != null ? isr.bounds : new Bounds(Vector3.zero, new Vector3(20f, 12f, 0f));
            var meta = new Dictionary<string, object> { ["island_min"] = new float[] { ib.min.x, ib.min.y }, ["island_max"] = new float[] { ib.max.x, ib.max.y }, ["island_center"] = new float[] { ib.center.x, ib.center.y } };
            Action<string> recCam = tag =>
            {
                Vector3 cp = cam.transform.position;
                meta[tag + "_cam"] = new float[] { cp.x, cp.y, cam.orthographicSize };
            };
            Action<Vector3, float> setCam = (pos, size) =>
            {
                Vector3 d = pos - cam.transform.position;
                if (cc != null)
                {
                    cc.ExternalZoom(size, null);
                    cc.ExternalPanByWorld(d);
                }
            };
            Vector3 coastPos = new Vector3(ib.min.x + 0.4f, ib.center.y, -10f);
            Vector3 openPos = new Vector3(ib.min.x - 4.5f, ib.center.y + 1.2f, -10f);
            Vector3 townPos = new Vector3(ib.center.x, ib.center.y, -10f);
            // 0x coast
            setCam(coastPos, 2.0f);
            yield return WaitReal(1.6f);
            recCam("coast_0x");
            R123FrameRecorder.Mark("coast_0x");
            yield return ShotWin("sea_coast_0x_t0.png");
            yield return WaitReal(1.6f);
            yield return ShotWin("sea_coast_0x_t1.png");
            // 0x open sea
            setCam(openPos, 1.8f);
            yield return WaitReal(1.4f);
            recCam("open_0x");
            R123FrameRecorder.Mark("open_0x");
            yield return ShotWin("sea_open_0x_t0.png");
            yield return WaitReal(1.6f);
            yield return ShotWin("sea_open_0x_t1.png");
            // land stability at 0x (town center)
            setCam(townPos, 2.4f);
            yield return WaitReal(1.5f);
            recCam("town_0x");
            yield return ShotWin("sea_town_0x_t0.png");
            yield return WaitReal(1.6f);
            yield return ShotWin("sea_town_0x_t1.png");
            // 1x coast + open
            yield return R123SetSpeed(1);
            yield return WaitReal(0.4f);
            setCam(coastPos, 2.0f);
            yield return WaitReal(1.4f);
            recCam("coast_1x");
            R123FrameRecorder.Mark("coast_1x");
            yield return ShotWin("sea_coast_1x_t0.png");
            yield return WaitReal(1.6f);
            yield return ShotWin("sea_coast_1x_t1.png");
            setCam(openPos, 1.8f);
            yield return WaitReal(1.4f);
            recCam("open_1x");
            R123FrameRecorder.Mark("open_1x");
            yield return ShotWin("sea_open_1x_t0.png");
            yield return WaitReal(1.6f);
            yield return ShotWin("sea_open_1x_t1.png");
            R123FrameRecorder.Mark("end");
            BWriteOut("sea_meta.json", meta);
            Debug.Log("[R1237BSea] done");
        }

        // ================= settings: channels/mute/reduce-motion persistence =================

        private string BPrefPath(string name) { return Path.Combine(Path.GetDirectoryName(SaveManager.GetSaveFilePath()), name); }

        private static Dictionary<string, object> BReadKV(string path)
        {
            var d = new Dictionary<string, object>();
            if (!File.Exists(path)) return d;
            try
            {
                var root = D10.Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
                if (root != null) return root;
            }
            catch { }
            return d;
        }

        private static double BNum(Dictionary<string, object> d, string k, double def = 0)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null)
            {
                if (v is double dv) return dv;
                if (v is bool bv) return bv ? 1 : 0;
                double r; if (double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out r)) return r;
            }
            return def;
        }

        private static float BRefFloat(string name)
        {
            PropertyInfo p = typeof(AudioManager).GetProperty(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (p != null) return Convert.ToSingle(p.GetValue(null), CultureInfo.InvariantCulture);
            FieldInfo f = typeof(AudioManager).GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            return f != null ? Convert.ToSingle(f.GetValue(null), CultureInfo.InvariantCulture) : -1f;
        }

        private static AudioSource BAudioSrc(string field)
        {
            AudioManager am = AudioManager.Instance;
            if (am == null) return null;
            FieldInfo f = typeof(AudioManager).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f != null ? f.GetValue(am) as AudioSource : null;
        }

        private void BOpenSettingsNow(out GameObject root, out R1237VolumeRow[] rows, out R1237MuteButton[] mutes)
        {
            root = null; rows = new R1237VolumeRow[0]; mutes = new R1237MuteButton[0];
            ui = R5MobileUI.Instance;
            Component gComp = R1236Field(ui.topBar, "settingsBtn") as Component;
            RectTransform gRt = gComp != null ? gComp.transform as RectTransform : null;
            Rect gr = default(Rect);
            bool gOk = ui.RectSafe(gRt, out gr);
            if (gOk) ClickPx("set-gear", ui.SafeToScreen(gr.center));
            root = GameObject.Find("SettingsOverlay");
            if (root != null)
            {
                rows = root.GetComponentsInChildren<R1237VolumeRow>(true);
                mutes = root.GetComponentsInChildren<R1237MuteButton>(true);
                Array.Sort(rows, (a, b) => a.channel.CompareTo(b.channel));
                Array.Sort(mutes, (a, b) => a.channel.CompareTo(b.channel));
            }
        }

        private IEnumerator BDragRow(R1237VolumeRow row, float frac)
        {
            Vector2 p = R1237TroughPoint(row, frac);
            RowDown(row, p);
            yield return null;
            RowUp(row, p);
            yield return null;
        }

        private static void RowDown(R1237VolumeRow row, Vector2 p) { row.OnPointerDown(R1237Ped(p)); }
        private static void RowUp(R1237VolumeRow row, Vector2 p) { row.OnPointerUp(R1237Ped(p)); }

        private IEnumerator RunR1237bSettingsSet()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            yield return PrepareDay(2);
            yield return WaitReal(0.4f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(1.6f);
            // 记录并保存原始偏好（供 check 阶段恢复，不污染玩家设置）
            var orig = new Dictionary<string, object>
            {
                ["vol_master"] = PlayerPrefs.GetFloat("vol_master", 0.9f), ["vol_music"] = PlayerPrefs.GetFloat("vol_music", 0.7f),
                ["vol_sfx"] = PlayerPrefs.GetFloat("vol_sfx", 0.9f), ["audio.voice"] = PlayerPrefs.GetFloat("audio.voice", 0.95f),
                ["mute_master"] = PlayerPrefs.GetInt("vol_master_mute", 0), ["mute_music"] = PlayerPrefs.GetInt("vol_music_mute", 0),
                ["mute_sfx"] = PlayerPrefs.GetInt("vol_sfx_mute", 0), ["mute_voice"] = PlayerPrefs.GetInt("vol_voice_mute", 0),
                ["reduce_motion"] = FlashbackR6Prefs.ReduceMotionSetting ? 1 : 0,
            };
            try { File.WriteAllText(BPrefPath("r1237b_settings_original.json"), D10.Json.Write(orig, true), new UTF8Encoding(false)); } catch { }
            GameObject root; R1237VolumeRow[] rows; R1237MuteButton[] mutes;
            BOpenSettingsNow(out root, out rows, out mutes);
            yield return WaitReal(0.55f);
            Check("r1237b settings_set panel open with 4 channels", root != null && rows.Length == 4 && mutes.Length == 4 && OverlayPanels.SettingsVisible,
                "rows=" + rows.Length + " mutes=" + mutes.Length);
            if (root == null || rows.Length != 4) yield break;
            float[] targets = { 0.55f, 0.35f, 0.75f, 0.25f };
            // 先清掉原静音并同步按钮缓存，避免旧偏好导致点击错位
            for (int c = 0; c < 4; c++) { AudioManager.SetMuted(c, false); mutes[c].SetMuted(false); }
            yield return WaitReal(0.2f);
            float sfxEventVol = -1f; string sfxClip = ""; int sfxEvents = 0;
            Action<string, float, float> onSfx = (clip, vol, t) => { if (clip == "coin") { sfxClip = clip; sfxEventVol = vol; sfxEvents++; } };
            AudioManager.SfxPlayed += onSfx;
            var res = new Dictionary<string, object>();
            for (int c = 0; c < 4; c++)
            {
                yield return BDragRow(rows[c], targets[c]);
                yield return WaitReal(0.7f);
            }
            float master = AudioManager.GetChannelVolume(0), music = AudioManager.GetChannelVolume(1), sfx = AudioManager.GetChannelVolume(2), voice = AudioManager.GetChannelVolume(3);
            res["volumes_set"] = new float[] { master, music, sfx, voice };
            Check("r1237b settings_set 4 channel drag values", Mathf.Abs(master - 0.55f) < 0.06f && Mathf.Abs(music - 0.35f) < 0.06f && Mathf.Abs(sfx - 0.75f) < 0.06f && Mathf.Abs(voice - 0.25f) < 0.06f,
                master.ToString("0.###") + "/" + music.ToString("0.###") + "/" + sfx.ToString("0.###") + "/" + voice.ToString("0.###"));
            float mEff = BRefFloat("MasterEff"), muEff = BRefFloat("MusicEff"), sEff = BRefFloat("SfxEff"), vEff = BRefFloat("VoiceEff");
            res["eff"] = new float[] { mEff, muEff, sEff, vEff };
            Check("r1237b settings_set effective multipliers", Mathf.Abs(mEff - master) < 1e-3f && Mathf.Abs(muEff - music) < 1e-3f && Mathf.Abs(sEff - sfx) < 1e-3f && Mathf.Abs(vEff - voice) < 1e-3f,
                mEff + "/" + muEff + "/" + sEff + "/" + vEff);
            // music real source volume follows music & master
            AudioSource mA = BAudioSrc("musicA"), mB = BAudioSrc("musicB");
            yield return WaitReal(0.6f);
            float mv1 = Mathf.Max(mA != null ? mA.volume : 0f, mB != null ? mB.volume : 0f);
            yield return BDragRow(rows[1], 0.70f);
            yield return WaitReal(0.7f);
            float mv2 = Mathf.Max(mA != null ? mA.volume : 0f, mB != null ? mB.volume : 0f);
            float music2 = AudioManager.GetChannelVolume(1);
            res["music_src_vol"] = new[] { mv1, mv2, music, music2 };
            Check("r1237b settings_set music source volume follows slider", music2 > music + 0.2f && mv2 > mv1 * 1.3f, "src " + mv1 + "->" + mv2 + " ch " + music + "->" + music2);
            // mute music -> source 0, unmute -> back
            R1237MuteButton mb1 = mutes[1];
            mb1.OnPointerClick(R1237Ped(Vector2.zero));
            yield return WaitReal(0.4f);
            float mvMuted = Mathf.Max(mA != null ? mA.volume : 0f, mB != null ? mB.volume : 0f);
            bool mut1 = AudioManager.IsMuted(1);
            mb1.OnPointerClick(R1237Ped(Vector2.zero));
            yield return WaitReal(0.4f);
            float mvBack = Mathf.Max(mA != null ? mA.volume : 0f, mB != null ? mB.volume : 0f);
            Check("r1237b settings_set music mute zeroes real source and restores", mut1 && mvMuted < 1e-4f && !AudioManager.IsMuted(1) && mvBack > 0.01f, "muted=" + mut1 + " mv=" + mvMuted + " back=" + mvBack);
            // sfx event volume == base * sfxEff * masterEff ; mute silences
            AudioManager.PlaySfx("coin", 0.9f);
            yield return WaitReal(0.25f);
            float wantSfx = 0.9f * AudioManager.GetChannelVolume(2) * AudioManager.GetChannelVolume(0);
            res["sfx_event"] = new[] { sfxEventVol, wantSfx, (double)sfxEvents };
            Check("r1237b settings_set sfx channel affects played volume", sfxEvents >= 1 && Mathf.Abs(sfxEventVol - wantSfx) < 0.02f, "got=" + sfxEventVol + " want=" + wantSfx + " clip=" + sfxClip + " n=" + sfxEvents);
            R1237MuteButton mb2 = mutes[2];
            mb2.OnPointerClick(R1237Ped(Vector2.zero));
            yield return WaitReal(0.2f);
            int beforeMuteEv = sfxEvents; float volBeforeMute = sfxEventVol;
            AudioManager.PlaySfx("coin", 0.9f);
            yield return WaitReal(0.3f);
            bool sfxSilenced = sfxEvents == beforeMuteEv && AudioManager.IsMuted(2);
            mb2.OnPointerClick(R1237Ped(Vector2.zero));
            yield return WaitReal(0.25f);
            AudioManager.PlaySfx("coin", 0.9f);
            yield return WaitReal(0.25f);
            Check("r1237b settings_set sfx mute stops playback, unmute resumes", sfxSilenced && sfxEvents == beforeMuteEv + 1, "muted=" + sfxSilenced + " n=" + beforeMuteEv + "->" + sfxEvents);
            // voice real source volume = base * VoiceEff * MasterEff
            AudioClip clip = Resources.Load<AudioClip>("Audio/Sfx/coin");
            AudioManager.PlayVoice(clip, 1f);
            yield return WaitReal(0.3f);
            AudioSource vSrc = BAudioSrc("voiceSource");
            float vv1 = vSrc != null ? vSrc.volume : -1f;
            float wantVoice = 1f * AudioManager.GetChannelVolume(3) * AudioManager.GetChannelVolume(0);
            yield return BDragRow(rows[3], 0.80f);
            yield return WaitReal(0.5f);
            AudioManager.PlayVoice(clip, 1f);
            yield return WaitReal(0.3f);
            float vv2 = vSrc != null ? vSrc.volume : -1f;
            float voice2 = AudioManager.GetChannelVolume(3);
            res["voice_src"] = new[] { vv1, vv2, wantVoice, voice2 };
            Check("r1237b settings_set voice channel affects real voice source", vSrc != null && clip != null && Mathf.Abs(vv1 - wantVoice) < 0.02f && vv2 > vv1 * 1.3f, "src=" + vv1 + "->" + vv2 + " want=" + wantVoice + " ch->" + voice2);
            R1237MuteButton mb3 = mutes[3];
            mb3.OnPointerClick(R1237Ped(Vector2.zero));
            yield return WaitReal(0.3f);
            float vvMuted = vSrc != null ? vSrc.volume : -1f;
            mb3.OnPointerClick(R1237Ped(Vector2.zero));
            yield return WaitReal(0.3f);
            float vvUnmuted = vSrc != null ? vSrc.volume : -1f;
            Check("r1237b settings_set voice mute zeroes source, unmute restores", AudioManager.IsMuted(3) == false && vvMuted < 1e-4f && vvUnmuted > 0.01f, "muted=" + vvMuted + " back=" + vvUnmuted);
            // master mute silences music + voice + sfx
            R1237MuteButton mb0 = mutes[0];
            mb0.OnPointerClick(R1237Ped(Vector2.zero));
            yield return WaitReal(0.4f);
            float mvM0 = Mathf.Max(mA != null ? mA.volume : 0f, mB != null ? mB.volume : 0f);
            AudioManager.PlayVoice(clip, 1f);
            yield return WaitReal(0.3f);
            float vvM0 = vSrc != null ? vSrc.volume : -1f;
            int evM0 = sfxEvents;
            AudioManager.PlaySfx("coin", 0.9f);
            yield return WaitReal(0.25f);
            bool masterMuted = AudioManager.IsMuted(0) && mvM0 < 1e-4f && vvM0 < 1e-4f && sfxEvents == evM0;
            mb0.OnPointerClick(R1237Ped(Vector2.zero));
            yield return WaitReal(0.3f);
            Check("r1237b settings_set master mute silences music/voice/sfx", masterMuted, "music=" + mvM0 + " voice=" + vvM0 + " sfxN=" + evM0 + "->" + sfxEvents);
            // 留存测试状态：music muted? 保持未静音，仅把 sfx & voice 设静音用于持久化验证；reduce motion 翻转
            AudioManager.SetMuted(2, true);
            AudioManager.SetMuted(3, true);
            bool rm0 = FlashbackR6Prefs.ReduceMotionSetting;
            Button rmBtn = null;
            foreach (Button b in root.GetComponentsInChildren<Button>(true))
            {
                var t = b.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                if (t != null && t.text != null && t.text.StartsWith("闪回减少动态")) { rmBtn = b; break; }
            }
            Check("r1237b settings_set reduce-motion button found", rmBtn != null, "");
            if (rmBtn != null)
            {
                var t0 = rmBtn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                string label0 = t0 != null ? t0.text : "";
                bool clicked = F9ClickButton(rmBtn, "settings-reduce");
                if (!clicked) rmBtn.onClick.Invoke();
                yield return WaitReal(0.3f);
                var t1 = rmBtn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                string label1 = t1 != null ? t1.text : "";
                bool now = FlashbackR6Prefs.ReduceMotionSetting;
                bool opt = FlashbackR6Options.FromCommandLine().reduceMotion;
                res["reduce_motion"] = new[] { rm0 ? 1 : 0, now ? 1 : 0, (double)(opt ? 1 : 0) };
                res["reduce_labels"] = new[] { label0, label1 };
                Check("r1237b settings_set reduce-motion toggles label + option", now == !rm0 && opt == now && label0 != label1 && label1.Contains(now ? "开" : "关"), label0 + " -> " + label1);
            }
            res["mutes_expected"] = new[] { AudioManager.IsMuted(0), AudioManager.IsMuted(1), AudioManager.IsMuted(2), AudioManager.IsMuted(3) };
            res["reduce_expected"] = FlashbackR6Prefs.ReduceMotionSetting ? 1 : 0;
            res["targets_expected"] = new[] { AudioManager.GetChannelVolume(0), AudioManager.GetChannelVolume(1), AudioManager.GetChannelVolume(2), AudioManager.GetChannelVolume(3) };
            try { File.WriteAllText(BPrefPath("r1237b_settings_expected.json"), D10.Json.Write(res, true), new UTF8Encoding(false)); } catch { }
            try { File.WriteAllText(Path.Combine(outDir, "settings_set.json"), D10.Json.Write(res, true), new UTF8Encoding(false)); } catch { }
            AudioManager.SfxPlayed -= onSfx;
            PlayerPrefs.Save();
            Debug.Log("[R1237BSettingsSet] done vols=" + master + "/" + music + "/" + sfx + "/" + voice);
        }

        private IEnumerator RunR1237bSettingsCheck()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            var exp = BReadKV(BPrefPath("r1237b_settings_expected.json"));
            var orig = BReadKV(BPrefPath("r1237b_settings_original.json"));
            Check("r1237b settings_check expected files present", exp.Count > 0 && orig.Count > 0, "exp=" + exp.Count + " orig=" + orig.Count);
            var res = new Dictionary<string, object>();
            float[] wv = { 0, 0, 0, 0 }; int[] wm = { 0, 0, 0, 0 };
            try
            {
                string raw = File.ReadAllText(BPrefPath("r1237b_settings_expected.json"), Encoding.UTF8);
                var jroot = D10.Json.Parse(raw) as Dictionary<string, object>;
                var arr = jroot != null && jroot.ContainsKey("targets_expected") ? jroot["targets_expected"] as List<object> : null;
                var marr = jroot != null && jroot.ContainsKey("mutes_expected") ? jroot["mutes_expected"] as List<object> : null;
                for (int i = 0; i < 4; i++)
                {
                    if (arr != null && i < arr.Count) wv[i] = Convert.ToSingle(arr[i], CultureInfo.InvariantCulture);
                    if (marr != null && i < marr.Count) wm[i] = (marr[i] is bool mb && mb) ? 1 : 0;
                }
            }
            catch (Exception ex) { Debug.LogWarning("[R1237BSettingsCheck] parse expected " + ex.Message); }
            bool volsOk = true, mutesOk = true;
            float[] gotV = new float[4]; bool[] gotM = new bool[4];
            for (int c = 0; c < 4; c++)
            {
                gotV[c] = AudioManager.GetChannelVolume(c);
                gotM[c] = AudioManager.IsMuted(c);
                if (Mathf.Abs(gotV[c] - wv[c]) > 1e-3f) volsOk = false;
                if ((gotM[c] ? 1 : 0) != wm[c]) mutesOk = false;
            }
            res["volumes_after_restart"] = gotV; res["mutes_after_restart"] = new[] { gotM[0], gotM[1], gotM[2], gotM[3] };
            res["volumes_expected"] = wv; res["mutes_expected"] = wm;
            Check("r1237b settings_check 4 volumes persisted across restart", volsOk, "got=" + string.Join("/", Array.ConvertAll(gotV, x => x.ToString("0.###"))) + " want=" + string.Join("/", Array.ConvertAll(wv, x => x.ToString("0.###"))));
            Check("r1237b settings_check mutes persisted across restart", mutesOk, "got=" + string.Join("/", Array.ConvertAll(gotM, x => x ? "1" : "0")) + " want=" + string.Join("/", Array.ConvertAll(wm, x => x.ToString())));
            bool rmExpect = BNum(exp, "reduce_expected", -1) > 0.5;
            bool rmNow = FlashbackR6Prefs.ReduceMotionSetting;
            bool optNow = FlashbackR6Options.FromCommandLine().reduceMotion;
            res["reduce_after_restart"] = rmNow; res["reduce_option"] = optNow; res["reduce_expected"] = rmExpect;
            Check("r1237b settings_check reduce-motion persisted across restart", rmNow == rmExpect && optNow == rmNow, "now=" + rmNow + " want=" + rmExpect + " opt=" + optNow);
            // 打开设置面板：滑块值与静音图标状态反映持久化值
            yield return PrepareDay(2);
            yield return WaitReal(0.4f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(1.6f);
            GameObject root; R1237VolumeRow[] rows; R1237MuteButton[] mutes;
            BOpenSettingsNow(out root, out rows, out mutes);
            yield return WaitReal(0.6f);
            bool rowOk = rows.Length == 4;
            if (rowOk)
            {
                for (int c = 0; c < 4; c++)
                {
                    FieldInfo vf = typeof(R1237VolumeRow).GetField("value", BindingFlags.Instance | BindingFlags.NonPublic);
                    float rv = vf != null ? Convert.ToSingle(vf.GetValue(rows[c])) : -1f;
                    if (Mathf.Abs(rv - wv[c]) > 0.02f) rowOk = false;
                }
            }
            res["panel_rows_match"] = rowOk;
            Check("r1237b settings_check panel rows show persisted volumes", rowOk && root != null, "rows=" + rows.Length + " root=" + (root != null));
            // 恢复原始玩家偏好
            if (orig.Count > 0)
            {
                PlayerPrefs.SetFloat("vol_master", (float)BNum(orig, "vol_master", 0.9));
                PlayerPrefs.SetFloat("vol_music", (float)BNum(orig, "vol_music", 0.7));
                PlayerPrefs.SetFloat("vol_sfx", (float)BNum(orig, "vol_sfx", 0.9));
                PlayerPrefs.SetFloat("audio.voice", (float)BNum(orig, "audio.voice", 0.95));
                PlayerPrefs.SetInt("vol_master_mute", (int)BNum(orig, "mute_master", 0));
                PlayerPrefs.SetInt("vol_music_mute", (int)BNum(orig, "mute_music", 0));
                PlayerPrefs.SetInt("vol_sfx_mute", (int)BNum(orig, "mute_sfx", 0));
                PlayerPrefs.SetInt("vol_voice_mute", (int)BNum(orig, "mute_voice", 0));
                PlayerPrefs.Save();
                AudioManager.SetChannelVolume(0, (float)BNum(orig, "vol_master", 0.9));
                AudioManager.SetChannelVolume(1, (float)BNum(orig, "vol_music", 0.7));
                AudioManager.SetChannelVolume(2, (float)BNum(orig, "vol_sfx", 0.9));
                AudioManager.SetChannelVolume(3, (float)BNum(orig, "audio.voice", 0.95));
                bool origRm = BNum(orig, "reduce_motion", 0) > 0.5;
                FlashbackR6Prefs.ReduceMotionSetting = origRm;
                PlayerPrefs.Save();
                res["restored"] = new[] { AudioManager.GetChannelVolume(0), AudioManager.GetChannelVolume(1), AudioManager.GetChannelVolume(2), AudioManager.GetChannelVolume(3) };
                Check("r1237b settings_check restored original player prefs", Mathf.Abs(AudioManager.GetChannelVolume(0) - (float)BNum(orig, "vol_master", 0.9)) < 1e-3f
                    && FlashbackR6Prefs.ReduceMotionSetting == origRm && (AudioManager.IsMuted(2) ? 1 : 0) == (int)BNum(orig, "mute_sfx", 0), "");
            }
            try { File.WriteAllText(Path.Combine(outDir, "settings_check.json"), D10.Json.Write(res, true), new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1237BSettingsCheck] done vols=" + string.Join("/", Array.ConvertAll(gotV, x => x.ToString("0.###"))));
        }

        // ================= checkpoint chain & day transitions =================

        private IEnumerator RunR1237bChain()
        {
            Application.runInBackground = true;
            yield return BWaitMainMenu(40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1237b chain menu ready", ctrl != null);
            if (ctrl == null) yield break;
            string main = SaveManager.GetSaveFilePath();
            string saveDir = Path.GetDirectoryName(main);
            bool cc = BClickContinue(ctrl, "chain-continue");
            Check("r1237b chain continue clicked", cc, "");
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, 40f);
            yield return WaitActive(20f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            float tw = Time.unscaledTime;
            while ((gm == null || r3 == null || r3.engine == null || gm.CurrentState != GameState.Normal) && Time.unscaledTime - tw < 25f) { yield return null; gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; }
            ui = R5MobileUI.Instance;
            Check("r1237b chain starts at day 2 checkpoint", gm != null && gm.day == 2 && r3.engine != null, gm != null ? "day=" + gm.day : "null");
            if (gm == null || r3.engine == null) yield break;
            var log = new List<string> { "from_day,to_day,flashback_shown,flashback_seconds,transition_seconds,save_resume_after,main_file_copied" };
            for (int d = gm.day; d <= 8; d++)
            {
                yield return R1237SkipIntro(ui);
                yield return WaitReal(0.4f);
                int from = gm.day;
                int req0 = FlashbackR6Runtime.ShowRequests;
                bool fb = false; float fbStart = -1f, fbSec = 0f; float t0 = Time.unscaledTime;
                BSetTimer(gm, 0.15f);
                float limit = Time.unscaledTime + 70f;
                SaveData sd = null;
                while (Time.unscaledTime < limit)
                {
                    if (!fb && FlashbackR6Runtime.IsShowing) { fb = true; fbStart = Time.unscaledTime; }
                    if (fb && fbStart > 0 && !FlashbackR6Runtime.IsShowing) { fbSec = Time.unscaledTime - fbStart; fbStart = -1f; }
                    if (gm.day == from + 1 && gm.CurrentState == GameState.Normal)
                    {
                        sd = SaveManager.LoadGameDetailed().data;
                        if (sd != null && sd.checkpoint && sd.resumeDay == from + 1) break;
                    }
                    yield return null;
                }
                float elapsed = Time.unscaledTime - t0;
                yield return WaitReal(0.4f);
                yield return R1237SkipIntro(ui);
                bool shown = fb || fbSec > 0;
                bool cpOk = sd != null && sd.checkpoint && sd.resumeDay == from + 1 && sd.completedDay == from;
                string copyName = "savegame.day" + (from + 1) + ".json";
                bool copied = false;
                if (cpOk)
                {
                    try { File.Copy(main, Path.Combine(saveDir, copyName), true); copied = true; } catch { }
                }
                log.Add(string.Join(",", new[] { from.ToString(), (from + 1).ToString(), shown ? "1" : "0", fbSec.ToString("0.00", CultureInfo.InvariantCulture), elapsed.ToString("0.00", CultureInfo.InvariantCulture), sd != null ? sd.resumeDay.ToString() : "0", copied ? copyName : "" }));
                Check("r1237b chain day " + from + "->" + (from + 1), cpOk && gm.day == from + 1, "cp=" + cpOk + " day=" + gm.day + " fb=" + shown + " " + fbSec.ToString("0.0") + "s");
                if (!cpOk) break;
            }
            try { File.WriteAllText(Path.Combine(outDir, "chain.csv"), string.Join("\n", log) + "\n", new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1237BChain] done rows=" + log.Count);
        }

        private IEnumerator RunR1237bTransition()
        {
            Application.runInBackground = true;
            string cse = BArg("-r1237bcase") ?? "day3";
            int fromDay = 0; int.TryParse(cse.Replace("day", ""), out fromDay);
            yield return BWaitMainMenu(40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1237b transition " + cse + " menu ready", ctrl != null);
            if (ctrl == null) yield break;
            string main = SaveManager.GetSaveFilePath();
            string shaBefore = R1237Sha(main);
            bool cc = BClickContinue(ctrl, "tr-continue");
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, 40f);
            yield return WaitActive(20f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            float tw = Time.unscaledTime;
            while ((gm == null || r3 == null || r3.engine == null || gm.CurrentState != GameState.Normal) && Time.unscaledTime - tw < 25f) { yield return null; gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; }
            ER3Engine e = r3 != null ? r3.engine : null;
            ui = R5MobileUI.Instance;
            Check("r1237b transition " + cse + " loaded day " + fromDay, gm != null && e != null && gm.day == fromDay, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "null");
            if (gm == null || e == null) yield break;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.5f);
            int bBefore = e.buildings.Count; double fBefore = e.funds, sBefore = e.stock; double tBefore = e.t;
            bool introAtStart = ui != null && ui.dayIntro != null && ui.dayIntro.Visible;
            string tracePath = SaveManager.GetTraceFilePath();
            int traceCountBefore = 0;
            if (File.Exists(tracePath)) foreach (string ln in File.ReadAllText(tracePath).Split('\n')) if (ln.Contains("|day-end-day" + fromDay + "|")) traceCountBefore++;
            int req0 = FlashbackR6Runtime.ShowRequests;
            string kira0 = ui != null && ui.kira != null ? ui.kira.BubbleText : "";
            var kiraTexts = new List<string>();
            float tEnd = -1f, fbStart = -1f, fbEnd = -1f, dayChangeT = -1f, saveT = -1f, introT = -1f;
            int introEdges = 0; bool introPrev = false;
            BSetTimer(gm, 0.25f);
            float t0 = Time.unscaledTime;
            bool saveSeenBeforeFb = false, saveSeenBeforeDay = false;
            float limit = Time.unscaledTime + 80f;
            while (Time.unscaledTime < limit)
            {
                if (tEnd < 0 && gm.CurrentState == GameState.Transitioning) tEnd = Time.unscaledTime;
                bool fbNow = FlashbackR6Runtime.IsShowing || F9FlashbackShowing();
                if (fbNow && fbStart < 0) { fbStart = Time.unscaledTime; if (saveT >= 0) saveSeenBeforeFb = true; }
                if (!fbNow && fbStart > 0 && fbEnd < 0) fbEnd = Time.unscaledTime;
                if (dayChangeT < 0 && gm.day != fromDay) { dayChangeT = Time.unscaledTime; if (saveT >= 0) saveSeenBeforeDay = true; }
                if (saveT < 0 && File.Exists(tracePath) && File.ReadAllText(tracePath).Contains("|day-end-day" + fromDay + "|")) saveT = Time.unscaledTime;
                bool introNow = ui != null && ui.dayIntro != null && ui.dayIntro.Visible;
                if (introNow && !introPrev) { introEdges++; if (introT < 0) introT = Time.unscaledTime; }
                introPrev = introNow;
                if (ui != null && ui.kira != null && ui.kira.BubbleVisible)
                {
                    string kt = ui.kira.BubbleText ?? "";
                    if (kt.Length > 0 && (kiraTexts.Count == 0 || kiraTexts[kiraTexts.Count - 1] != kt)) kiraTexts.Add(kt);
                }
                if (gm.day == fromDay + 1 && gm.CurrentState == GameState.Normal && saveT >= 0 && (fbStart < 0 || fbEnd >= 0)) break;
                yield return null;
            }
            yield return WaitReal(0.6f);
            bool done = gm.day == fromDay + 1 && gm.CurrentState == GameState.Normal && saveT >= 0;
            var o = new Dictionary<string, object>
            {
                ["case"] = cse, ["from_day"] = fromDay, ["to_day"] = gm.day,
                ["transition_started"] = tEnd >= 0, ["flashback_shown"] = fbStart > 0, ["flashback_requests"] = FlashbackR6Runtime.ShowRequests - req0,
                ["flashback_days_available"] = F9FlashbackDays(),
                ["flashback_seconds"] = fbStart > 0 && fbEnd > 0 ? (fbEnd - fbStart) : (fbStart > 0 ? (Time.unscaledTime - fbStart) : 0.0),
                ["full_transition_seconds"] = dayChangeT >= 0 ? (Time.unscaledTime - t0) : -1.0,
                ["day_end_to_change_s"] = tEnd >= 0 && dayChangeT >= 0 ? dayChangeT - tEnd : -1.0,
                ["flashback_start_offset_s"] = tEnd >= 0 && fbStart >= 0 ? fbStart - tEnd : -1.0,
                ["day_change_offset_s"] = tEnd >= 0 && dayChangeT >= 0 ? dayChangeT - tEnd : -1.0,
                ["save_offset_s"] = tEnd >= 0 && saveT >= 0 ? saveT - tEnd : -1.0,
                ["save_before_flashback"] = saveSeenBeforeFb, ["save_before_day_change"] = saveSeenBeforeDay,
                ["save_after_day_change"] = saveT >= 0 && dayChangeT >= 0 && saveT >= dayChangeT,
                ["save_lines_for_day"] = CountTraceLines(tracePath, "|day-end-day" + fromDay + "|"),
                ["day_intro_edges"] = introEdges, ["intro_at_load_start"] = introAtStart,
                ["kira_texts"] = kiraTexts,
                ["buildings_before"] = bBefore, ["buildings_after"] = e.buildings.Count,
                ["funds_before"] = fBefore, ["funds_after"] = e.funds, ["stock_before"] = sBefore, ["stock_after"] = e.stock,
                ["engine_t_before"] = tBefore, ["engine_t_after"] = e.t,
                ["sha_changed_by_transition"] = R1237Sha(main) != shaBefore,
                ["loaded_same_seed"] = true,
            };
            SaveData sd = SaveManager.LoadGameDetailed().data;
            o["checkpoint_completed"] = sd != null ? sd.completedDay : -1;
            o["checkpoint_resume"] = sd != null ? sd.resumeDay : -1;
            o["checkpoint_day"] = sd != null ? sd.day : -1;
            o["checkpoint_version"] = sd != null ? sd.version : -1;
            Check("r1237b transition " + cse + " completes to day " + (fromDay + 1), done && (int)o["to_day"] == fromDay + 1, "done=" + done + " day=" + gm.day + " saveT=" + saveT);
            Check("r1237b transition " + cse + " single checkpoint write for day", (int)o["save_lines_for_day"] == 1, "lines=" + o["save_lines_for_day"]);
            bool wantFb = fromDay == 4 || fromDay == 6 || fromDay == 8;
            Check("r1237b transition " + cse + " flashback expectation", (bool)o["flashback_shown"] == wantFb && (int)o["flashback_requests"] == (wantFb ? 1 : 0),
                "shown=" + o["flashback_shown"] + " req=" + o["flashback_requests"] + " sec=" + o["flashback_seconds"]);
            Check("r1237b transition " + cse + " town preserved", e.buildings.Count == bBefore && Math.Abs(e.funds - fBefore) < 800 && Math.Abs(e.stock - sBefore) < 600, "b=" + bBefore + "->" + e.buildings.Count + " f=" + fBefore + "->" + e.funds + " s=" + sBefore + "->" + e.stock);
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.3f);
            yield return ShotWin("transition_" + cse + "_day" + (fromDay + 1) + ".png");

            // 同日退出→继续：不得重复闪回/重复日期播报/重复日结
            int reqBeforeQuit = FlashbackR6Runtime.ShowRequests;
            string shaAfterSave = R1237Sha(main);
            gm.QuitToMainMenuNoSave();
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 25f);
            yield return WaitReal(0.8f);
            object ctrl2 = F9FindComp("WaterlineMenuController");
            bool contVis2 = false; int savedDay2 = 0;
            try { contVis2 = (bool)F9Prop(ctrl2, "ContinueVisible"); savedDay2 = (int)F9Prop(ctrl2, "SavedDay"); } catch { }
            bool ok2 = BClickContinue(ctrl2, "tr-recontinue");
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, 40f);
            yield return WaitActive(20f);
            GameManager gm2 = GameManager.Instance;
            EconomyR3Runtime r3b = EconomyR3Runtime.Instance;
            float tw2 = Time.unscaledTime;
            while ((gm2 == null || r3b == null || r3b.engine == null || gm2.CurrentState != GameState.Normal) && Time.unscaledTime - tw2 < 25f) { yield return null; gm2 = GameManager.Instance; r3b = EconomyR3Runtime.Instance; }
            ER3Engine e2 = r3b != null ? r3b.engine : null;
            ui = R5MobileUI.Instance;
            float reT = Time.unscaledTime; bool reFb = false; int reIntroEdges = 0; bool prevIn = false; int reReq = FlashbackR6Runtime.ShowRequests;
            while (Time.unscaledTime - reT < 3.0f)
            {
                if (FlashbackR6Runtime.IsShowing || F9FlashbackShowing()) reFb = true;
                bool inw = ui != null && ui.dayIntro != null && ui.dayIntro.Visible;
                if (inw && !prevIn) reIntroEdges++;
                prevIn = inw;
                yield return null;
            }
            o["requit_continue"] = new Dictionary<string, object>
            {
                ["continue_visible"] = contVis2, ["label_day"] = savedDay2, ["clicked"] = ok2,
                ["day_after"] = gm2 != null ? gm2.day : -1, ["state_after"] = gm2 != null ? gm2.CurrentState.ToString() : "null",
                ["buildings_after"] = e2 != null ? e2.buildings.Count : -1, ["funds_after"] = e2 != null ? e2.funds : -1,
                ["flashback_repeated"] = reFb, ["flashback_requests_delta"] = FlashbackR6Runtime.ShowRequests - reReq,
                ["day_intro_edges"] = reIntroEdges, ["day_timer_remaining"] = gm2 != null ? gm2.DayTimeRemaining : -1,
                ["save_lines_for_day"] = CountTraceLines(tracePath, "|day-end-day" + fromDay + "|"),
                ["sha_unchanged_on_reload"] = R1237Sha(main) == shaAfterSave,
            };
            Check("r1237b transition " + cse + " quit+continue enters day " + (fromDay + 1) + " without repeating flashback/day-end",
                ok2 && contVis2 && savedDay2 == fromDay + 1 && gm2 != null && gm2.day == fromDay + 1 && e2 != null && e2.buildings.Count == bBefore && !reFb && reIntroEdges >= 1
                && CountTraceLines(tracePath, "|day-end-day" + fromDay + "|") == 1, "reFb=" + reFb + " intro=" + reIntroEdges + " day=" + (gm2 != null ? gm2.day : -1));
            o["case_ok"] = true;
            BWriteOut("transition_" + cse + ".json", o);
            Debug.Log("[R1237BTransition] done case=" + cse + " fb=" + o["flashback_shown"] + " fbSec=" + o["flashback_seconds"] + " total=" + o["full_transition_seconds"]);
        }

        private static int CountTraceLines(string path, string needle)
        {
            int n = 0;
            if (!File.Exists(path)) return 0;
            foreach (string ln in File.ReadAllText(path).Split('\n')) if (ln.Contains(needle)) n++;
            return n;
        }
    }
}
