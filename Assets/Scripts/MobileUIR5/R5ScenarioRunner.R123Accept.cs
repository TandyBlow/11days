using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.3.4 menu/opening visual acceptance: cold start, 20s idle, hover/sweep/droplets, prologue blink, tutorial economy.
    public partial class R5ScenarioRunner
    {
        private static Vector2 R123RectCenterScreen(RectTransform rt)
        {
            if (rt == null) return Vector2.zero;
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, c[i]);
                mn = Vector2.Min(mn, sp); mx = Vector2.Max(mx, sp);
            }
            return (mn + mx) * 0.5f;
        }

        private IEnumerator RunR123MenuShowcase()
        {
            f9Report.Clear(); f9Shots.Clear();
            float t0 = Time.unscaledTime;
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 35f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("menu cold start reaches MainMenu", ctrl != null && SceneManager.GetActiveScene().name == "MainMenu_Waterline",
                "scene=" + SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            yield return WaitReal(2.0f);
            R123FrameRecorder.Mark("menu_ready");
            yield return ShotWin("menu_01_ready.png");
            float idle0 = Time.unscaledTime;
            yield return WaitReal(20.0f);
            float idleDur = Time.unscaledTime - idle0;
            R123FrameRecorder.Mark("menu_idle_end");
            Check("menu 20s idle held without input", idleDur >= 19.9f && idleDur < 21.5f, "seconds=" + idleDur.ToString("0.00"));
            yield return ShotWin("menu_02_after_20s_idle.png");

            object btn1 = F9CallRet(ctrl, "ButtonRef", 1);
            F9Call(ctrl, "HoverButton", 1, true);
            bool hoverEngaged = F9BoolProp(btn1, "Engaged");
            yield return WaitReal(0.45f);
            bool hoverBubble = F9BoolProp(btn1, "BubbleVisible");
            R123FrameRecorder.Mark("hover_newgame");
            F9Call(ctrl, "HoverButton", 1, true);
            yield return WaitReal(0.55f);
            F9Call(ctrl, "BurstButton", 1);
            yield return WaitReal(0.22f);
            bool burstBubble = F9BoolProp(btn1, "BubbleVisible");
            Check("menu button hover engages", hoverEngaged && hoverBubble, "engaged=" + hoverEngaged + " bubble=" + hoverBubble);
            Check("menu button burst droplets visible", burstBubble, "bubble=" + burstBubble);
            yield return WaitReal(0.45f);
            F9Call(ctrl, "HoverButton", 1, false);
            yield return WaitReal(0.2f);
            for (int bi = 2; bi <= 4; bi++)
            {
                object bb = F9CallRet(ctrl, "ButtonRef", bi);
                if (bb == null) continue;
                F9Call(ctrl, "HoverButton", bi, true);
                yield return WaitReal(0.7f);
                F9Call(ctrl, "HoverButton", bi, false);
                yield return WaitReal(0.15f);
            }
            R123FrameRecorder.Mark("hover_done");

            F9Call(ctrl, "OpenSettingsPanel");
            yield return WaitReal(1.2f);
            bool settingsOpen = F9BoolProp(ctrl, "PanelOpen");
            object panels = F9FindComp("WaterlinePanels");
            float dropDia = panels != null && F9Prop(panels, "DropletVisualDiameter") is float dd ? dd : -1f;
            bool dropOk = dropDia >= 26f && dropDia <= 32f;
            R123FrameRecorder.Mark("settings_open");
            yield return ShotWin("menu_03_settings_droplets.png");
            yield return WaitReal(1.4f);
            F9Call(ctrl, "ClosePanelsAnimated");
            yield return WaitReal(1.0f);
            bool settingsClosed = !F9BoolProp(ctrl, "PanelOpen");
            Check("menu settings opens with droplet handles", settingsOpen && dropOk, "open=" + settingsOpen + " dropletDia=" + dropDia.ToString("0.0"));
            Check("menu panels close", settingsClosed, "open=" + F9BoolProp(ctrl, "PanelOpen"));

            object b1now = F9CallRet(ctrl, "ButtonRef", 1);
            Button nb = b1now != null ? F9Prop(b1now, "Button") as Button : null;
            R123FrameRecorder.Mark("newgame_click");
            bool clickedPx = nb != null && F9ClickButton(nb, "menu-newgame");
            bool fallbackClick = false;
            if (!clickedPx) { F9Call(ctrl, "ClickButton", 1); fallbackClick = true; }
            Check("menu new game button clicked", clickedPx || fallbackClick, "px=" + clickedPx + " fallback=" + fallbackClick);
            yield return WaitReal(0.7f);
            if (SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9BoolProp(ctrl, "PanelOpen"))
            {
                F9Call(ctrl, "ConfirmNewGame");
                yield return WaitReal(0.3f);
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "Prologue", 30f);
            yield return F9Wait(() => F9PrologueDir() != null, 10f);
            object dir = F9PrologueDir();
            float proT0 = Time.unscaledTime;
            R123FrameRecorder.Mark("prologue_start");
            Check("menu new game reaches prologue", SceneManager.GetActiveScene().name == "Prologue" && dir != null,
                "scene=" + SceneManager.GetActiveScene().name + " fallback=" + fallbackClick);
            if (dir == null) yield break;

            float firstBlinkAt = -1f;
            yield return F9Wait(() => F9Line(dir) == "call", 12f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "call2", 6f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "awake" && F9Fully(dir), 12f);
            yield return WaitReal(0.5f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "beach", 6f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "usual", 6f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9IsChoice(dir) && F9ChoiceVisible(dir), 6f);
            yield return WaitReal(0.6f);
            F9Choose(dir, 0);
            yield return F9Wait(() => F9Line(dir) == "answerA", 6f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "answerA2", 6f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "intro", 6f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "intro2", 6f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Cg(dir) == 2 && F9Line(dir) == "hand", 12f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Cg(dir) == 2 && F9Line(dir) == "hand2" && F9Fully(dir), 12f);
            yield return ShotWin("menu_04_prologue_hand.png");
            float bw = Time.unscaledTime;
            while (Time.unscaledTime - bw < 9.5f)
            {
                if (F9IntProp(dir, "BlinkCount") > 0 && firstBlinkAt < 0f) firstBlinkAt = Time.unscaledTime - proT0;
                if (firstBlinkAt > 0f) break;
                yield return WaitReal(0.08f);
            }
            R123FrameRecorder.Mark("prologue_blink_window_end");
            Check("prologue Kira auto blink observed", firstBlinkAt > 0f, "firstBlinkAt=" + firstBlinkAt.ToString("0.00") + " blinkCount=" + F9IntProp(dir, "BlinkCount"));
            yield return WaitReal(0.5f);
            F9ClickPrologue(dir, F9HandPoint(dir));
            yield return F9Wait(() => F9Cg(dir) == 3 && F9Line(dir) == "view", 12f);
            if (firstBlinkAt < 0f)
            {
                float vw = Time.unscaledTime;
                while (Time.unscaledTime - vw < 5f)
                {
                    if (F9IntProp(dir, "BlinkCount") > 0 && firstBlinkAt < 0f) firstBlinkAt = Time.unscaledTime - proT0;
                    if (firstBlinkAt > 0f) break;
                    yield return WaitReal(0.08f);
                }
            }
            Check("prologue hand interaction advances to view", F9Cg(dir) == 3 && F9Line(dir) == "view", "cg=" + F9Cg(dir) + " line=" + F9Line(dir));
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "dream", 6f);
            yield return WaitReal(0.6f);
            yield return ShotWin("menu_05_prologue_cloud.png");
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "dream2", 6f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "invite", 6f);
            yield return F9CompleteLineWait(dir, 8f);
            R123FrameRecorder.Mark("prologue_end");
            F9Advance(dir);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && F9Handoff() != null, 18f);
            object handoff = F9Handoff();
            Check("prologue reaches game scene", SceneManager.GetActiveScene().name == "SampleScene" && handoff != null, "scene=" + SceneManager.GetActiveScene().name);
            if (handoff == null) yield break;
            if (cam == null) cam = Camera.main;
            yield return F9Wait(() => F9HDialogueVisible(handoff), 12f);
            yield return F9Wait(() => F9HDialogueNext(handoff) || F9HStarted(handoff), 10f);
            if (!F9HStarted(handoff) && F9HDialogueTyping(handoff)) F9Call(handoff, "DebugAdvanceLine");
            yield return F9Wait(() => F9HStarted(handoff) || F9HDialogueNext(handoff), 8f);
            if (!F9HStarted(handoff) && F9HDialogueNext(handoff)) F9Call(handoff, "DebugAdvanceLine");
            yield return F9Wait(() => handoff != null && F9HStarted(handoff), 10f);
            yield return WaitActive(8f);
            ui = R5MobileUI.Instance;
            GameManager gms = GameManager.Instance;
            EconomyR3Runtime rts = EconomyR3Runtime.Instance;
            yield return F9Wait(() => gms != null && rts != null && rts.engine != null && ui != null && ui.Active, 8f);
            ER3Engine es = rts != null ? rts.engine : null;
            R123FrameRecorder.Mark("tutorial_start");
            Check("opening reaches manual tutorial", handoff != null && F9HStarted(handoff) && PrologueBridge.TutorialActive, "started=" + F9HStarted(handoff));
            if (gms == null || es == null || ui == null) { Check("opening tutorial runtime ready", false); yield break; }
            yield return WaitReal(0.4f);
            Check("opening tutorial step0", F9HStep(handoff) == 0, "step=" + F9HStep(handoff));
            Vector2 tbuildC;
            bool gotTBuild = BoundsCenter("action.build", out tbuildC);
            Check("opening tutorial build button", gotTBuild);
            if (gotTBuild) ClickSafe("tutorial-build", tbuildC);
            yield return F9Wait(() => F9HStep(handoff) == 1 && ui.catalog.IsOpen, 5f);
            Check("opening tutorial step1 menu", F9HStep(handoff) == 1 && ui.catalog.IsOpen && ui.catalog.SelectedCat == 5,
                "step=" + F9HStep(handoff) + " open=" + ui.catalog.IsOpen + " cat=" + ui.catalog.SelectedCat);
            yield return WaitReal(0.6f);
            int roadCard = -1;
            for (int i = 0; i < ui.catalog.CardCount; i++)
            {
                string cid; bool unl; double ccost;
                if (ui.catalog.TryGetCardItem(i, out cid, out unl, out ccost) && cid == "road") { roadCard = i; break; }
            }
            Check("opening tutorial road card found", roadCard >= 0, "idx=" + roadCard);
            if (roadCard >= 0)
            {
                Vector2 rc;
                if (ui.catalog.TryGetCardCenterSafe(roadCard, out rc)) ClickSafe("tutorial-road-card", rc);
            }
            BuildingData roadData = R5Data.DataFor("road", false);
            yield return F9Wait(() => F9HStep(handoff) == 2 && gms.CurrentState == GameState.Building, 5f);
            Check("opening tutorial step2 road", F9HStep(handoff) == 2 && gms.CurrentState == GameState.Building && ui.placement.CurrentMode == R5PlacementUi.Mode.Road,
                "step=" + F9HStep(handoff) + " state=" + gms.CurrentState + " mode=" + ui.placement.CurrentMode);
            yield return WaitReal(0.35f);
            int rx = -1, ry = -1;
            for (int y = 44; y <= 68 && rx < 0; y++)
                for (int x = 20; x <= 42; x++)
                {
                    if (x + roadData.width > es.w || y + roadData.height > es.h) continue;
                    if (!F9RectTouchesPlaza(x, y, roadData.width, roadData.height)) continue;
                    if (!rts.CanPlaceBuilding(roadData, x, y)) continue;
                    if (ui.touch.IsOverUi(CellPx(x, y))) continue;
                    rx = x; ry = y; break;
                }
            Check("opening tutorial road cell", rx >= 0, rx + "," + ry);
            if (rx >= 0)
            {
                Vector2Int startC = new Vector2Int(rx, ry);
                yield return R123PanToCell(rx, ry, roadData.width, roadData.height,
                    () => ui.placement.RoadStartCell == startC && ui.placement.RoadPhase == R123RoadPhase.Start, 6f);
                yield return null;
                Check("opening tutorial road start", ui.placement.RoadPathCount == 1 && ui.placement.ConfirmInteractable,
                    "cell=" + ui.placement.RoadStartCell.x + "," + ui.placement.RoadStartCell.y + " path=" + ui.placement.RoadPathCount + " confirm=" + ui.placement.ConfirmInteractable);
                Vector2 confC;
                bool gotConf = BoundsCenter("placement.confirm", out confC);
                Check("opening tutorial confirm visible", gotConf && ui.placement.ConfirmVisible, "got=" + gotConf + " vis=" + ui.placement.ConfirmVisible);
                R123ClickAction("confirm");
                yield return F9Wait(() => ui.placement.RoadPhase == R123RoadPhase.End, 3f);
                Check("opening tutorial road locked", ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadHasStart,
                    "phase=" + ui.placement.RoadPhase + " path=" + ui.placement.RoadPathCount);
                gotConf = BoundsCenter("placement.confirm", out confC);
                if (gotConf) R123ClickAction("confirm");
            }
            yield return F9Wait(() => F9HStep(handoff) >= 3, 6f);
            ER3Building roadB = null;
            foreach (ER3Building b in es.buildings) if (b.is_road) { roadB = b; break; }
            Check("opening tutorial road in r3", F9HStep(handoff) >= 3 && roadB != null && roadB.state == 1, "step=" + F9HStep(handoff));
            yield return F9Wait(() => F9HStep(handoff) == 4, 5f);
            Check("opening tutorial step4", F9HStep(handoff) == 4 && gms.CurrentState == GameState.Normal && !ui.catalog.IsOpen,
                "step=" + F9HStep(handoff) + " state=" + gms.CurrentState + " cat=" + ui.catalog.IsOpen);
            R123FrameRecorder.Mark("tutorial_road_done");
            yield return F9ManualTutorialPilot(handoff);
            yield return WaitReal(0.4f);
            bool tutDone = !PrologueBridge.TutorialActive;
            double gross = 0;
            ER3Engine e = R5Data.Engine;
            if (e != null) gross = F9ManualTutorialIncome(e);
            R123FrameRecorder.Mark("economy_start");
            Check("opening tutorial completes to economy", tutDone && gross > 0, "gross=" + gross.ToString("0.###") + " err=" + r123TutLastErr);
            yield return WaitReal(1.5f);
            yield return ShotWin("menu_06_economy_day1.png");
            R123FrameRecorder.Mark("record_stop");
            R123FrameRecorder.Stop();
            float blinkAfter = firstBlinkAt;
            var rep = new Dictionary<string, object>
            {
                ["menu_ready_rel"] = 2.0, ["menu_idle_seconds"] = Math.Round(idleDur, 2),
                ["hover_engaged"] = hoverEngaged, ["hover_bubble"] = hoverBubble, ["burst_bubble"] = burstBubble,
                ["settings_open"] = settingsOpen, ["droplet_diameter_px"] = Math.Round(dropDia, 1),
                ["newgame_pointer_click"] = clickedPx, ["newgame_fallback"] = fallbackClick,
                ["first_blink_at_s"] = Math.Round((double)blinkAfter, 2),
                ["tutorial_done"] = tutDone, ["tutorial_gross_income"] = Math.Round(gross, 3),
                ["elapsed_s"] = Math.Round((double)(Time.unscaledTime - t0), 1),
            };
            try { File.WriteAllText(Path.Combine(outDir, "menu_showcase_report.json"), ER3Json.Write(rep, true), new UTF8Encoding(false)); } catch { }
            Debug.Log("[R123Menu] done firstBlink=" + blinkAfter.ToString("0.00") + " gross=" + gross.ToString("0.##") + " elapsed=" + (Time.unscaledTime - t0).ToString("0.0"));
        }
    }
}
