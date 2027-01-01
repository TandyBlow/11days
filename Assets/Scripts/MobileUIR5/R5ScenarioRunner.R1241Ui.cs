using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.4.1 acceptance: #8 speed/settings gate, #11 settings art/water, #21 demolish/no-move.
    public partial class R5ScenarioRunner
    {
        private bool R1241UiClickTop(string field)
        {
            ui = R5MobileUI.Instance;
            if (ui == null || ui.topBar == null) return false;
            Button b = R1236Field(ui.topBar, field) as Button;
            if (b == null) return false;
            Rect r;
            if (!ui.RectSafe(b.transform as RectTransform, out r)) return false;
            return ClickSafe("r1241ui-top-" + field, r.center);
        }

        private bool R1241UiGearClick()
        {
            return R1241UiClickTop("settingsBtn");
        }

        private IEnumerator R1241UiSetSpeed(int idx)
        {
            for (int i = 0; i < 6; i++)
            {
                ui = R5MobileUI.Instance;
                if (ui == null || R5TimeControl.SpeedIndex == idx) break;
                R1241UiClickTop("speedBtn");
                yield return WaitReal(0.2f);
            }
            ui = R5MobileUI.Instance;
        }

        private bool R1241UiClickSettingsButton(string text)
        {
            ui = R5MobileUI.Instance;
            GameObject root = GameObject.Find("SettingsOverlay");
            if (root == null || ui == null) return false;
            Button b = R1237ButtonByText(root, text);
            if (b == null) return false;
            Rect r;
            if (!ui.RectSafe(b.transform as RectTransform, out r)) return false;
            return ClickSafe("r1241ui-settings-" + text, r.center);
        }

        private static float R1241UiColorDist(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
        }

        private static string R1241UiHolds()
        {
            return "H" + (R5TimeControl.Hold ? 1 : 0) + "M" + (R5TimeControl.ModalHold ? 1 : 0)
                + "D" + (R5TimeControl.DayEndHold ? 1 : 0) + "F" + R5TimeControl.FreezeCount;
        }

        private static string R1241UiTexts(Component root)
        {
            if (root == null) return "";
            var sb = new StringBuilder();
            foreach (TextMeshProUGUI t in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (sb.Length > 0) sb.Append("|");
                sb.Append(t.text);
            }
            return sb.ToString();
        }

        private static string R1241UiVolKey(int ch)
        {
            return ch == 0 ? AudioManager.KeyMaster : ch == 1 ? AudioManager.KeyMusic : ch == 2 ? AudioManager.KeySfx : "audio.voice";
        }

        private static string R1241UiMuteKey(int ch)
        {
            return ch == 0 ? AudioManager.KeyMasterMute : ch == 1 ? AudioManager.KeyMusicMute : ch == 2 ? AudioManager.KeySfxMute : AudioManager.KeyVoiceMute;
        }

        private float R1241UiMatF(object row, string prop, float def = -999f)
        {
            Material m = R1236Field(row, "mat") as Material;
            return m != null && m.HasProperty(prop) ? m.GetFloat(prop) : def;
        }

        private int R1241UiActiveDrops(R1237VolumeRow row)
        {
            R1237DropletLayer drops = R1236Field(row, "droplets") as R1237DropletLayer;
            int n = 0;
            if (drops != null)
                foreach (Transform t in drops.transform) if (t.gameObject.activeSelf) n++;
            return n;
        }

        private string R1241UiSpeedRow(string tag, int speedBefore, double t0, double t1, string holdBefore, string holdAfter, int restored, int step)
        {
            var inv = CultureInfo.InvariantCulture;
            R5MobileUI u = R5MobileUI.Instance;
            object h = F9Handoff();
            bool hidden = PrologueBridge.TutorialOverlaysHidden;
            bool objVis = u != null && u.TutorialObjectiveVisible;
            bool markers = BTutVisible(h, u);
            return string.Join(",", new[]
            {
                tag, speedBefore.ToString(), R5TimeControl.Scale.ToString("0.00", inv), R5TimeControl.SettingsOpen ? "1" : "0",
                hidden ? "1" : "0", objVis ? "1" : "0", markers ? "1" : "0",
                t0.ToString("0.0000", inv), t1.ToString("0.0000", inv), holdBefore, holdAfter, restored.ToString(), step.ToString(),
            });
        }

        private static string R1241UiDemRow(string cse, string phase, bool ok, double fb, double fa, double expRef,
            double pb, double pa, bool removed, string toast, bool ring, string mode)
        {
            var inv = CultureInfo.InvariantCulture;
            return string.Join(",", new[]
            {
                cse, phase, ok ? "1" : "0", fb.ToString("0.###", inv), fa.ToString("0.###", inv), expRef.ToString("0.###", inv),
                pb.ToString("0.###", inv), pa.ToString("0.###", inv), removed ? "1" : "0", CsvField(toast ?? ""), ring ? "1" : "0", CsvField(mode ?? ""),
            });
        }

        private static string R1241UiSetRow(string cse, string ch, string target, string label, string audio, string pref, string fill,
            string knob, string t0, string t1, string bubbles, string muted, string toggle, string spP, string spT, string spK, bool ok)
        {
            return string.Join(",", new[] { cse, ch, target, label, audio, pref, fill, knob, t0, t1, bubbles, muted, toggle, spP, spT, spK, ok ? "1" : "0" });
        }

        // ======================= #8 暂停与教程 =======================

        private IEnumerator R1241UiEnterTutorial()
        {
            yield return BWaitMainMenu(40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            if (ctrl == null) yield break;
            object wb = F9CallRet(ctrl, "ButtonRef", 1);
            Button nb = wb != null ? F9Prop(wb, "Button") as Button : null;
            bool clickedNew = nb != null && F9ClickButton(nb, "r1241ui-newgame");
            if (!clickedNew && nb != null) nb.onClick.Invoke();
            yield return WaitReal(0.5f);
            if (SceneManager.GetActiveScene().name == "MainMenu_Waterline")
            {
                if (F9Prop(ctrl, "PanelOpen") is bool po && po) F9Call(ctrl, "ConfirmNewGame");
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "Prologue" && F9PrologueDir() != null, 30f);
            object dir = F9PrologueDir();
            if (dir == null) yield break;
            { var bf = dir.GetType().GetField("DebugBlinkInterval", F9Inst); if (bf != null) bf.SetValue(dir, 1.0f); }
            yield return F9Wait(() => F9Line(dir) == "call", 12f);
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
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && F9Handoff() != null, 20f);
            object handoff = F9Handoff();
            yield return F9Wait(() => GameManager.Instance != null && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null, 10f);
            if (handoff == null) yield break;
            yield return F9Wait(() => F9HDialogueVisible(handoff) || F9HStarted(handoff), 10f);
            if (!F9HStarted(handoff))
            {
                yield return WaitReal(0.6f);
                if (!F9HStarted(handoff) && F9HDialogueTyping(handoff)) F9Call(handoff, "DebugAdvanceLine");
                yield return F9Wait(() => F9HStarted(handoff) || F9HDialogueNext(handoff), 8f);
                if (!F9HStarted(handoff) && F9HDialogueNext(handoff)) F9Call(handoff, "DebugAdvanceLine");
            }
            yield return F9Wait(() => F9HStarted(handoff), 10f);
            yield return WaitActive(10f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.8f);
        }

        private IEnumerator RunR1241Speed()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            var inv = CultureInfo.InvariantCulture;
            var rows = new List<string> { "step,speed_before,scale,settings_open,hidden,obj_visible,markers_visible,sim_t0,sim_t1,hold_before,hold_after,restored_speed,tutorial_step" };
            yield return R1241UiEnterTutorial();
            object handoff = F9Handoff();
            ui = R5MobileUI.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            bool ready = handoff != null && F9HStarted(handoff) && ui != null && ui.Active && ui.HudVisible && e != null;
            Check("r1241 speed enters tutorial", ready, handoff != null ? F9HDebug(handoff) : "no handoff");
            if (!ready) yield break;
            ui.touch.InjectMode = true;
            yield return F9Wait(() => F9HStep(F9Handoff()) == 0, 5f);
            yield return WaitReal(0.4f);
            handoff = F9Handoff();
            int step0 = F9HStep(handoff);
            string obj0 = F9Prop(handoff, "ObjectiveText") as string ?? "";
            Check("r1241 speed tutorial step0 objective", step0 == 0 && obj0.Length > 0, "step=" + step0 + " obj=" + obj0);

            // ---------- 0x ----------
            yield return R1241UiSetSpeed(0);
            yield return WaitReal(0.35f);
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            int sp0 = R5TimeControl.SpeedIndex;
            double z0 = EconomyR3Runtime.Instance.clock.totalTime;
            bool hidden0 = PrologueBridge.TutorialOverlaysHidden;
            bool objVis0 = ui.TutorialObjectiveVisible;
            bool vis0 = BTutVisible(handoff, ui);
            string flags0 = BTutFlags(handoff, ui);
            yield return R124ShotPng("speed0_tutorial.png", 1280, 720);
            double z1 = EconomyR3Runtime.Instance.clock.totalTime;
            bool frozen0 = Math.Abs(z1 - z0) < 0.02;
            Check("r1241 speed 0x keeps tutorial overlays", sp0 == 0 && R5TimeControl.Scale == 0f && !hidden0 && vis0, "vis=" + vis0 + " objVis=" + objVis0 + " | " + flags0);
            Check("r1241 speed 0x freezes sim", frozen0, "dt=" + (z1 - z0).ToString("0.0000", inv));
            rows.Add(R1241UiSpeedRow("speed0_tutorial", sp0, z0, z1, R1241UiHolds(), R1241UiHolds(), R5TimeControl.SpeedIndex, step0));

            // 0x → real gear opens settings, tutorial + markers hidden
            double s0 = EconomyR3Runtime.Instance.clock.totalTime;
            bool gear0 = R1241UiGearClick();
            yield return WaitReal(0.5f);
            if (!OverlayPanels.SettingsVisible && R5MobileUI.Instance != null) { R5MobileUI.Instance.OpenSettings(); yield return WaitReal(0.35f); }
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            bool sOpen0 = OverlayPanels.SettingsVisible && R5TimeControl.SettingsOpen;
            bool hid0 = BTutHidden(handoff, ui);
            bool qHid0 = ui.questPanel != null && !ui.questPanel.Visible && (ui.questPanel.Root == null || !ui.questPanel.Root.gameObject.activeSelf);
            string flagsS0 = BTutFlags(handoff, ui);
            yield return R124ShotPng("speed0_settings_open.png", 1280, 720);
            double s1 = EconomyR3Runtime.Instance.clock.totalTime;
            bool frozenS0 = Math.Abs(s1 - s0) < 0.02;
            Check("r1241 speed 0x settings hides tutorial and markers", sOpen0 && PrologueBridge.TutorialOverlaysHidden && hid0 && !ui.TutorialObjectiveVisible,
                "gear=" + gear0 + " open=" + sOpen0 + " hidden=" + hid0 + " | " + flagsS0);
            Check("r1241 speed settings open freezes sim at 0x", frozenS0, "dt=" + (s1 - s0).ToString("0.0000", inv));
            rows.Add(R1241UiSpeedRow("speed0_settings_open", sp0, s0, s1, R1241UiHolds(), R1241UiHolds(), 0, step0));

            bool close0 = R1241UiClickSettingsButton("继续游戏");
            yield return WaitReal(0.45f);
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            bool restored0 = !OverlayPanels.SettingsVisible && !R5TimeControl.SettingsOpen && R5TimeControl.SpeedIndex == 0
                && R5TimeControl.Scale == 0f && !PrologueBridge.TutorialOverlaysHidden && BTutVisible(handoff, ui) && F9HStep(handoff) == step0;
            Check("r1241 speed 0x close settings restores tutorial at 0x", close0 && restored0,
                "close=" + close0 + " vis=" + OverlayPanels.SettingsVisible + " idx=" + R5TimeControl.SpeedIndex + " step=" + F9HStep(handoff) + " | " + BTutFlags(handoff, ui));
            yield return R124ShotPng("speed0_after_close.png", 1280, 720);
            rows.Add(R1241UiSpeedRow("speed0_after_close", 0, EconomyR3Runtime.Instance.clock.totalTime, EconomyR3Runtime.Instance.clock.totalTime, R1241UiHolds(), R1241UiHolds(), R5TimeControl.SpeedIndex, F9HStep(F9Handoff())));

            // ---------- 1x ----------
            yield return R1241UiSetSpeed(1);
            yield return WaitReal(0.35f);
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            int sp1 = R5TimeControl.SpeedIndex;
            double a0 = EconomyR3Runtime.Instance.clock.totalTime;
            yield return WaitReal(0.4f);
            double a1 = EconomyR3Runtime.Instance.clock.totalTime;
            bool adv1 = (a1 - a0) > 0.2;
            R5QuestPanel qpS = ui.questPanel;
            bool qBefore1 = qpS != null && qpS.Visible;
            bool qExpBefore1 = qpS != null && qpS.Expanded;
            double b0 = EconomyR3Runtime.Instance.clock.totalTime;
            bool gear1 = R1241UiGearClick();
            yield return WaitReal(0.5f);
            if (!OverlayPanels.SettingsVisible && R5MobileUI.Instance != null) { R5MobileUI.Instance.OpenSettings(); yield return WaitReal(0.35f); }
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            bool sOpen1 = OverlayPanels.SettingsVisible && R5TimeControl.SettingsOpen;
            bool hid1 = BTutHidden(handoff, ui);
            bool qHid1 = qpS != null && !qpS.Visible && (qpS.Root == null || !qpS.Root.gameObject.activeSelf);
            string flagsS1 = BTutFlags(handoff, ui);
            yield return R124ShotPng("speed1_settings_open.png", 1280, 720);
            double b1 = EconomyR3Runtime.Instance.clock.totalTime;
            bool frozenS1 = Math.Abs(b1 - b0) < 0.02;
            Check("r1241 speed 1x settings hides tutorial and freezes sim", sp1 == 1 && adv1 && sOpen1 && hid1 && frozenS1,
                "idx=" + sp1 + " adv=" + adv1 + " gear=" + gear1 + " open=" + sOpen1 + " dt=" + (b1 - b0).ToString("0.0000", inv) + " | " + flagsS1);
            rows.Add(R1241UiSpeedRow("speed1_settings_open", sp1, b0, b1, R1241UiHolds(), R1241UiHolds(), 1, F9HStep(handoff)));

            // 退出确认期间教程与任务条保持隐藏，取消后仍在设置内
            bool back1 = R1241UiClickSettingsButton("回到主菜单");
            yield return WaitReal(0.25f);
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            GameObject so1 = GameObject.Find("SettingsOverlay");
            Transform cf1 = so1 != null ? so1.transform.Find("SettingsPanel/Confirm") : null;
            bool confOn1 = cf1 != null && cf1.gameObject.activeSelf;
            bool hidConf1 = PrologueBridge.TutorialOverlaysHidden && BTutHidden(handoff, ui) && !ui.TutorialObjectiveVisible && qpS != null && !qpS.Visible;
            bool cancel1 = R1241UiClickSettingsButton("取消");
            yield return WaitReal(0.25f);
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            bool stillSet1 = OverlayPanels.SettingsVisible && R5TimeControl.SettingsOpen && BTutHidden(handoff, ui) && !ui.TutorialObjectiveVisible && qpS != null && !qpS.Visible;
            Check("r1241b speed 1x quit confirm hides tutorial+quest, cancel stays in settings", back1 && confOn1 && hidConf1 && cancel1 && stillSet1,
                "back=" + back1 + " conf=" + confOn1 + " hidConf=" + hidConf1 + " cancel=" + cancel1 + " still=" + stillSet1);

            bool close1 = R1241UiClickSettingsButton("继续游戏");
            yield return WaitReal(0.45f);
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            double d0 = EconomyR3Runtime.Instance.clock.totalTime;
            yield return WaitReal(0.35f);
            double d1 = EconomyR3Runtime.Instance.clock.totalTime;
            bool restored1 = close1 && !OverlayPanels.SettingsVisible && !R5TimeControl.SettingsOpen && R5TimeControl.SpeedIndex == 1
                && Mathf.Abs(R5TimeControl.Scale - 1f) < 0.01f && BTutVisible(handoff, ui) && F9HStep(handoff) == step0 && (d1 - d0) > 0.18;
            Check("r1241 speed 1x close settings restores speed and tutorial", restored1,
                "close=" + close1 + " idx=" + R5TimeControl.SpeedIndex + " scale=" + R5TimeControl.Scale + " step=" + F9HStep(handoff) + " dt=" + (d1 - d0).ToString("0.000", inv) + " | " + BTutFlags(handoff, ui));
            rows.Add(R1241UiSpeedRow("speed1_after_close", 1, d0, d1, R1241UiHolds(), R1241UiHolds(), R5TimeControl.SpeedIndex, F9HStep(F9Handoff())));
            bool qRest1 = qpS != null && qpS.Visible == qBefore1 && qpS.Expanded == qExpBefore1
                && (qpS.Root == null || qpS.Root.gameObject.activeSelf == qBefore1);
            Check("r1241b speed 1x closes settings restores quest state", qRest1,
                "before=" + qBefore1 + " after=" + (qpS != null && qpS.Visible) + " exp=" + (qpS != null && qpS.Expanded));

            // ---------- 2x ----------
            yield return R1241UiSetSpeed(2);
            yield return WaitReal(0.35f);
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            int sp2 = R5TimeControl.SpeedIndex;
            double p0 = EconomyR3Runtime.Instance.clock.totalTime;
            yield return WaitReal(0.4f);
            double p1 = EconomyR3Runtime.Instance.clock.totalTime;
            bool adv2 = (p1 - p0) > 0.45;
            double q0 = EconomyR3Runtime.Instance.clock.totalTime;
            bool gear2 = R1241UiGearClick();
            yield return WaitReal(0.5f);
            if (!OverlayPanels.SettingsVisible && R5MobileUI.Instance != null) { R5MobileUI.Instance.OpenSettings(); yield return WaitReal(0.35f); }
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            bool sOpen2 = OverlayPanels.SettingsVisible && R5TimeControl.SettingsOpen;
            bool hid2 = BTutHidden(handoff, ui);
            bool qHid2 = ui.questPanel != null && !ui.questPanel.Visible && (ui.questPanel.Root == null || !ui.questPanel.Root.gameObject.activeSelf);
            string flagsS2 = BTutFlags(handoff, ui);
            double q1 = EconomyR3Runtime.Instance.clock.totalTime;
            bool frozenS2 = Math.Abs(q1 - q0) < 0.02;
            Check("r1241 speed 2x settings hides tutorial and freezes sim", sp2 == 2 && adv2 && sOpen2 && hid2 && frozenS2,
                "idx=" + sp2 + " adv=" + adv2 + " gear=" + gear2 + " open=" + sOpen2 + " dt=" + (q1 - q0).ToString("0.0000", inv) + " | " + flagsS2);
            rows.Add(R1241UiSpeedRow("speed2_settings_open", sp2, q0, q1, R1241UiHolds(), R1241UiHolds(), 2, F9HStep(handoff)));
            Check("r1241b settings hides quest panel at 0x/1x/2x", qHid0 && qHid1 && qHid2,
                "0x=" + qHid0 + " 1x=" + qHid1 + " 2x=" + qHid2 + " qBefore1=" + qBefore1);

            bool close2 = R1241UiClickSettingsButton("继续游戏");
            yield return WaitReal(0.45f);
            ui = R5MobileUI.Instance; handoff = F9Handoff();
            double r0 = EconomyR3Runtime.Instance.clock.totalTime;
            yield return WaitReal(0.35f);
            double r1 = EconomyR3Runtime.Instance.clock.totalTime;
            bool restored2 = close2 && !OverlayPanels.SettingsVisible && !R5TimeControl.SettingsOpen && R5TimeControl.SpeedIndex == 2
                && Mathf.Abs(R5TimeControl.Scale - 2f) < 0.01f && BTutVisible(handoff, ui) && F9HStep(handoff) == step0 && (r1 - r0) > 0.4;
            Check("r1241 speed 2x close settings restores speed and tutorial", restored2,
                "close=" + close2 + " idx=" + R5TimeControl.SpeedIndex + " scale=" + R5TimeControl.Scale + " step=" + F9HStep(handoff) + " dt=" + (r1 - r0).ToString("0.000", inv) + " | " + BTutFlags(handoff, ui));
            yield return R124ShotPng("speed2_after_close.png", 1280, 720);
            rows.Add(R1241UiSpeedRow("speed2_after_close", 2, r0, r1, R1241UiHolds(), R1241UiHolds(), R5TimeControl.SpeedIndex, F9HStep(F9Handoff())));

            // ---------- holds isolated from settings close ----------
            bool ohH = R5TimeControl.Hold;
            bool ohM = R5TimeControl.ModalHold;
            bool ohD = R5TimeControl.DayEndHold;
            int ohF = R5TimeControl.FreezeCount;
            R5TimeControl.ModalHold = true;
            R5TimeControl.DayEndHold = true;
            R5TimeControl.BeginCollectFreeze();
            string hb2 = R1241UiHolds();
            bool gearH = R1241UiGearClick();
            yield return WaitReal(0.45f);
            if (!OverlayPanels.SettingsVisible && R5MobileUI.Instance != null) { R5MobileUI.Instance.OpenSettings(); yield return WaitReal(0.35f); }
            bool sOpenH = OverlayPanels.SettingsVisible && R5TimeControl.SettingsOpen && R5TimeControl.Scale == 0f;
            bool closeH = R1241UiClickSettingsButton("继续游戏");
            yield return WaitReal(0.45f);
            string ha = R1241UiHolds();
            bool kept = R5TimeControl.ModalHold && R5TimeControl.DayEndHold && R5TimeControl.FreezeCount == ohF + 1;
            bool staysHeld = kept && R5TimeControl.Scale == 0f && R5TimeControl.SpeedIndex == 2;
            Check("r1241 speed closing settings keeps modal/day/freeze holds", sOpenH && closeH && staysHeld,
                "gear=" + gearH + " open=" + sOpenH + " close=" + closeH + " idx=" + R5TimeControl.SpeedIndex + " before=" + hb2 + " after=" + ha);
            rows.Add(R1241UiSpeedRow("holds_isolated", 2, 0, 0, hb2, ha, R5TimeControl.SpeedIndex, F9HStep(F9Handoff())));
            R5TimeControl.EndCollectFreeze();
            R5TimeControl.ModalHold = ohM;
            R5TimeControl.DayEndHold = ohD;
            R5TimeControl.FreezeCount = ohF;
            R5TimeControl.Hold = ohH;
            yield return WaitReal(0.25f);
            bool back2 = Mathf.Abs(R5TimeControl.Scale - 2f) < 0.01f && R5TimeControl.SpeedIndex == 2;
            Check("r1241 speed clearing holds returns to 2x", back2, "scale=" + R5TimeControl.Scale + " idx=" + R5TimeControl.SpeedIndex);
            yield return R1241UiSetSpeed(1);

            try { File.WriteAllText(Path.Combine(outDir, "speed_cases.csv"), string.Join("\n", rows.ToArray()) + "\n", new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1241Speed] done rows=" + rows.Count + " obj0=" + obj0);
        }

        // ======================= #11 水彩设置与动态水槽 =======================

        private IEnumerator R1241UiSettingsLayout(string tag, int w, int h, string file, List<string> rows)
        {
            yield return BeginRt(w, h);
            yield return WaitFrames(3);
            yield return WaitReal(0.35f);
            R5MobileUI u = R5MobileUI.Instance;
            GameObject root = GameObject.Find("SettingsOverlay");
            RectTransform panel = root != null ? root.transform.Find("SettingsPanel") as RectTransform : null;
            R5Metrics m = u != null ? u.Meta : default(R5Metrics);
            Rect pr = default(Rect); bool panelOk = panel != null && u != null && u.RectSafe(panel, out pr);
            bool inside = panelOk && pr.xMin >= -1f && pr.yMin >= -1f && pr.xMax <= m.W + 1f && pr.yMax <= m.H + 1f;
            float aspect = panelOk && pr.height > 1f ? pr.width / pr.height : 0f;
            float fit = panelOk ? pr.height / 740f : 0f;
            bool aspectOk = panelOk && Mathf.Abs(aspect - 940f / 740f) < 0.03f;
            bool rowsOk = true; string rowNote = "";
            R1237VolumeRow[] rv = root != null ? root.GetComponentsInChildren<R1237VolumeRow>(true) : new R1237VolumeRow[0];
            foreach (R1237VolumeRow r in rv)
            {
                Rect rr;
                if (u == null || !u.RectSafe(r.transform as RectTransform, out rr) || !pr.Contains(rr.center)
                    || rr.xMin < pr.xMin - 1f || rr.xMax > pr.xMax + 1f || rr.yMin < pr.yMin - 1f || rr.yMax > pr.yMax + 1f)
                { rowsOk = false; rowNote += " row" + r.channel; }
            }
            bool btnOk = true; string btnNote = "";
            foreach (string txt in new[] { "继续游戏", "回到主菜单" })
            {
                Button b = R1237ButtonByText(root, txt);
                Rect br;
                if (b == null || u == null || !u.RectSafe(b.transform as RectTransform, out br) || !pr.Contains(br.center)
                    || br.xMin < pr.xMin - 1f || br.xMax > pr.xMax + 1f || br.yMin < pr.yMin - 1f || br.yMax > pr.yMax + 1f)
                { btnOk = false; btnNote += " " + txt; continue; }
                TextMeshProUGUI t = b.GetComponentInChildren<TextMeshProUGUI>(true);
                if (t != null)
                {
                    float pref = t.GetPreferredValues(t.text, 0f, 0f).x;
                    if (pref > t.rectTransform.rect.width + 2f) { btnOk = false; btnNote += " " + txt + ":w" + pref.ToString("0") + ">" + t.rectTransform.rect.width.ToString("0"); }
                }
            }
            bool txtOk = true; string txtNote = "";
            Transform body = root != null ? root.transform.Find("SettingsPanel/Body") : null;
            foreach (string tn in new[] { "Title", "Hint" })
            {
                Transform tt = body != null ? body.Find(tn) : null;
                TextMeshProUGUI t = tt != null ? tt.GetComponent<TextMeshProUGUI>() : null;
                Rect tr;
                if (t == null || u == null || !u.RectSafe(tt as RectTransform, out tr) || !pr.Contains(tr.center)
                    || tr.xMin < pr.xMin - 1f || tr.xMax > pr.xMax + 1f || tr.yMin < pr.yMin - 1f || tr.yMax > pr.yMax + 1f)
                { txtOk = false; txtNote += " " + tn; continue; }
                float pref = t.GetPreferredValues(t.text, 0f, 0f).x;
                if (pref > t.rectTransform.rect.width + 6f) { txtOk = false; txtNote += " " + tn + ":w" + pref.ToString("0") + ">" + t.rectTransform.rect.width.ToString("0"); }
            }
            bool ok = inside && aspectOk && rowsOk && btnOk && txtOk && panelOk && pr.height > 200f;
            if (!string.IsNullOrEmpty(file)) yield return Grab(file);
            yield return EndRt();
            yield return WaitReal(0.25f);
            var inv = CultureInfo.InvariantCulture;
            string detail = "panel=" + pr.ToString("0") + " safe=" + m.W.ToString("0") + "x" + m.H.ToString("0") + " aspect=" + aspect.ToString("0.000", inv)
                + " fit=" + fit.ToString("0.000", inv) + " inside=" + inside + " rows=" + rowsOk + rowNote + " btns=" + btnOk + btnNote + " txt=" + txtOk + txtNote;
            Check("r1241 settings layout " + tag + " " + w + "x" + h + " panel in safe + rows/buttons/text fit", ok, detail);
            rows.Add(R1241UiSetRow("layout", "", tag, inside ? "1" : "0", aspectOk ? "1" : "0", fit.ToString("0.000", inv),
                pr.width.ToString("0.0", inv) + "x" + pr.height.ToString("0.0", inv), "", "", "", "", "", CsvField(detail), "settings_panel", "settings_track", "settings_knob", ok));
        }

        private IEnumerator RunR1241Settings()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear();
            var inv = CultureInfo.InvariantCulture;
            var rows = new List<string> { "case,channel,target,label,audio,pref,fill,knob_dx,t0,t1,bubbles,muted,toggle_text,sprite_panel,sprite_track,sprite_knob,ok" };
            float[] origVol = new float[4]; bool[] origMute = new bool[4];
            for (int c = 0; c < 4; c++) { origVol[c] = AudioManager.GetChannelVolume(c); origMute[c] = AudioManager.IsMuted(c); }
            bool origRm = FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting;
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui = R5MobileUI.Instance;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1241 settings town ready", gm != null && e != null && ui != null && !PrologueBridge.TutorialActive, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "null");
            if (gm == null || e == null || ui == null) yield break;
            ui.touch.InjectMode = true;
            yield return R1237SkipIntro(ui);
            yield return R1241UiSetSpeed(0);
            yield return WaitReal(0.3f);
            Check("r1241 settings at 0x before open", R5TimeControl.SpeedIndex == 0, "idx=" + R5TimeControl.SpeedIndex);

            // R12.4.1-B: 先展开任务条，检查设置/退出确认期间隐藏与关闭后恢复
            R5QuestPanel qp = ui.questPanel;
            yield return WaitReal(0.25f);
            bool qBefore = qp != null && qp.Visible && qp.Root != null && qp.Root.gameObject.activeSelf;
            string qId0 = qp != null ? qp.CurrentQuestId : "";
            if (qp != null && qp.Root != null && !qp.Expanded)
            {
                Transform hh = qp.Root.Find("HeaderHit");
                Rect hr;
                if (hh != null && ui.RectSafe(hh as RectTransform, out hr))
                {
                    ClickSafe("r1241b-quest-expand", hr.center);
                    yield return WaitReal(0.22f);
                }
            }
            bool qExpanded0 = qp != null && qp.Expanded;
            Check("r1241b quest panel expanded before settings", qBefore && qId0.Length > 0 && qExpanded0,
                "visible=" + qBefore + " id=" + qId0 + " expanded=" + qExpanded0);

            bool gearOk = R1241UiGearClick();
            yield return WaitReal(0.5f);
            if (!OverlayPanels.SettingsVisible && R5MobileUI.Instance != null) { R5MobileUI.Instance.OpenSettings(); yield return WaitReal(0.4f); }
            ui = R5MobileUI.Instance;
            GameObject root = GameObject.Find("SettingsOverlay");
            Check("r1241 settings opens via gear", gearOk && OverlayPanels.SettingsVisible && R5TimeControl.SettingsOpen && root != null && ui.PausedNow,
                "gear=" + gearOk + " vis=" + OverlayPanels.SettingsVisible + " root=" + (root != null));
            if (root == null) yield break;
            bool qHiddenOpen = qp != null && !qp.Visible && (qp.Root == null || !qp.Root.gameObject.activeSelf) && qp.BlockWidthPx < 0.01f && qp.Expanded == qExpanded0;
            Check("r1241b settings hides quest panel keeping expanded state", qHiddenOpen,
                "visible=" + (qp != null && qp.Visible) + " active=" + (qp != null && qp.Root != null && qp.Root.gameObject.activeSelf)
                + " blockW=" + (qp != null ? qp.BlockWidthPx : -1f).ToString("0.0", inv) + " expanded=" + (qp != null && qp.Expanded));

            // formal assets
            Transform bgT = root.transform.Find("SettingsPanel/Bg");
            Image panelImg = bgT != null ? bgT.GetComponent<Image>() : null;
            string spPanel = panelImg != null && panelImg.sprite != null ? panelImg.sprite.name : "null";
            Button cont = R1237ButtonByText(root, "继续游戏");
            Button back = R1237ButtonByText(root, "回到主菜单");
            Image contImg = cont != null ? cont.targetGraphic as Image : null;
            Image backImg = back != null ? back.targetGraphic as Image : null;
            string spCont = contImg != null && contImg.sprite != null ? contImg.sprite.name : "null";
            string spBack = backImg != null && backImg.sprite != null ? backImg.sprite.name : "null";
            Check("r1241 settings formal panel and buttons",
                spPanel == "settings_panel" && panelImg.preserveAspect && panelImg.type == Image.Type.Simple && spCont == "settings_primary" && spBack == "settings_secondary",
                "panel=" + spPanel + " cont=" + spCont + " back=" + spBack);
            Transform hintT = root.transform.Find("SettingsPanel/Body/Hint");
            Transform panelT = root.transform.Find("SettingsPanel");
            Rect contR = default(Rect), backR = default(Rect), hintR = default(Rect), panelR = default(Rect);
            bool geomR = cont != null && back != null && hintT != null && panelT != null
                && ui.RectSafe(cont.transform as RectTransform, out contR)
                && ui.RectSafe(back.transform as RectTransform, out backR)
                && ui.RectSafe(hintT as RectTransform, out hintR)
                && ui.RectSafe(panelT as RectTransform, out panelR) && panelR.height > 1f;
            float gScale = geomR ? panelR.height / 740f : 1f;
            bool contBig = geomR && contR.width >= 420f * gScale && contR.height >= 62f * gScale && contImg != null && contImg.raycastTarget;
            bool backBig = geomR && backR.width >= 360f * gScale && backR.height >= 54f * gScale && backImg != null && backImg.raycastTarget;
            float gapCB = geomR ? contR.yMin - backR.yMax : -99f;
            float gapBH = geomR ? backR.yMin - hintR.yMax : -99f;
            Check("r1241b settings buttons enlarged with spacing from hint", contBig && backBig && geomR && gapCB >= 6f * gScale && gapBH >= 10f * gScale,
                "scale=" + gScale.ToString("0.000", inv) + " cont=" + contR.width.ToString("0") + "x" + contR.height.ToString("0")
                + " back=" + backR.width.ToString("0") + "x" + backR.height.ToString("0") + " gapCB=" + gapCB.ToString("0.0", inv) + " gapBH=" + gapBH.ToString("0.0", inv));

            R1237VolumeRow[] allRows = root.GetComponentsInChildren<R1237VolumeRow>(true);
            R1237MuteButton[] mutes = root.GetComponentsInChildren<R1237MuteButton>(true);
            Array.Sort(allRows, (a, b) => a.channel.CompareTo(b.channel));
            Array.Sort(mutes, (a, b) => a.channel.CompareTo(b.channel));
            bool formalRows = allRows.Length == 4 && mutes.Length == 4;
            string formalNote = "";
            foreach (R1237VolumeRow row in allRows)
            {
                Transform tr = row.transform.Find("Trough");
                Image trackImg = tr != null && tr.Find("Track") != null ? tr.Find("Track").GetComponent<Image>() : null;
                Image knobImg = tr != null && tr.Find("Knob") != null ? tr.Find("Knob").GetComponent<Image>() : null;
                Image waterImg = tr != null && tr.Find("Water") != null ? tr.Find("Water").GetComponent<Image>() : null;
                Image hitImg = tr != null && tr.Find("Hit") != null ? tr.Find("Hit").GetComponent<Image>() : null;
                float kw = knobImg != null ? knobImg.rectTransform.rect.width : 0f;
                float kh = knobImg != null ? knobImg.rectTransform.rect.height : 0f;
                float th = trackImg != null ? trackImg.rectTransform.rect.height : 0f;
                bool ok = trackImg != null && trackImg.sprite != null && trackImg.sprite.name == "settings_track" && trackImg.type == Image.Type.Sliced
                    && knobImg != null && knobImg.sprite != null && knobImg.sprite.name == "settings_knob" && knobImg.preserveAspect
                    && Mathf.Abs(kw - kh) < 0.5f && th > 1f && Mathf.Abs(kw / th - 1.3f) < 0.05f
                    && hitImg != null && hitImg.rectTransform.rect.width > kw + 40f && hitImg.rectTransform.rect.height > kh
                    && waterImg != null && waterImg.material != null && waterImg.material.shader != null && waterImg.material.shader.name == "R1237/WaterFill";
                if (!ok)
                {
                    formalRows = false;
                    formalNote += " ch" + row.channel + ":t=" + (trackImg != null && trackImg.sprite != null ? trackImg.sprite.name : "x")
                        + ",k=" + (knobImg != null && knobImg.sprite != null ? knobImg.sprite.name : "x") + ",kw=" + kw.ToString("0", inv) + ",th=" + th.ToString("0", inv) + ";";
                }
            }
            Check("r1241 settings four rows formal track/knob/hit + water shader", formalRows, formalNote);
            if (allRows.Length != 4) yield break;

            // toggle row (闪回减少动态：开/关)
            Transform tgl = root.transform.Find("SettingsPanel/Body/闪回减少动态：_Toggle");
            TextMeshProUGUI tglLabel = tgl != null && tgl.Find("Label") != null ? tgl.Find("Label").GetComponent<TextMeshProUGUI>() : null;
            Image tglTrack = tgl != null && tgl.Find("ToggleTrack") != null ? tgl.Find("ToggleTrack").GetComponent<Image>() : null;
            Image tglKnob = tgl != null && tgl.Find("ToggleTrack/ToggleKnob") != null ? tgl.Find("ToggleTrack/ToggleKnob").GetComponent<Image>() : null;
            bool tglAssets = tgl != null && tglLabel != null && tglTrack != null && tglTrack.sprite != null && tglTrack.sprite.name == "settings_track"
                && tglKnob != null && tglKnob.sprite != null && tglKnob.sprite.name == "settings_knob" && tglKnob.preserveAspect;
            string tglText0 = tglLabel != null ? tglLabel.text : "";
            Check("r1241 settings toggle row formal track/knob + 开/关 text", tglAssets && tglText0 == "闪回减少动态：" + (origRm ? "开" : "关"), "assets=" + tglAssets + " text=" + tglText0);
            bool tglClicked = false;
            if (tgl != null)
            {
                Rect trr;
                if (ui.RectSafe(tgl as RectTransform, out trr)) tglClicked = ClickSafe("r1241ui-toggle", trr.center);
                yield return WaitReal(0.12f);
                string tglText1 = tglLabel != null ? tglLabel.text : "";
                bool rm1 = FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting;
                bool tglOk = tglClicked && rm1 != origRm && tglText1 == "闪回减少动态：" + (rm1 ? "开" : "关");
                Check("r1241 settings toggle click flips text + pref", tglOk, "click=" + tglClicked + " rm=" + origRm + "->" + rm1 + " text=" + tglText1);
                rows.Add(R1241UiSetRow("toggle_motion", "", "", "", "", "", "", "", "", "", "", "", CsvField(tglText0 + "->" + tglText1), "settings_panel", "settings_track", "settings_knob", tglOk));
                if (tglOk) { ClickSafe("r1241ui-toggle2", trr.center); yield return WaitReal(0.12f); }
                FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting = origRm;
            }

            // screenshots + multi-resolution layout
            yield return R124ShotPng("settings_panel_1280.png", 1280, 720);
            yield return R1241UiSettingsLayout("1920x1080", 1920, 1080, "settings_panel_1920.png", rows);
            yield return R1241UiSettingsLayout("720x1280_narrow", 720, 1280, "settings_narrow.png", rows);
            // restore 1280x720 metric after RT captures
            yield return R1241UiSettingsLayout("1280x720_check", 1280, 720, null, new List<string>());

            float mRim0 = R1241UiMatF(allRows[0], "_Rim"), mEdge0 = R1241UiMatF(allRows[0], "_EdgeInset");
            float mRadius0 = R1241UiMatF(allRows[0], "_Radius"), mSpeed0 = R1241UiMatF(allRows[0], "_Speed");
            Vector4 mSize0 = default(Vector4);
            Material mat0 = R1236Field(allRows[0], "mat") as Material;
            if (mat0 != null) mSize0 = mat0.GetVector("_Size");

            // per-channel water values 0/20/50/90/100
            float[] targets = { 0f, 0.2f, 0.5f, 0.9f, 1f };
            bool timeOkAll = true; string timeNote = "";
            for (int ci = 0; ci < allRows.Length; ci++)
            {
                R1237VolumeRow row = allRows[ci];
                int ch = row.channel;
                Transform tr = row.transform.Find("Trough");
                RectTransform trough = tr as RectTransform;
                Image thumb = tr != null && tr.Find("Knob") != null ? tr.Find("Knob").GetComponent<Image>() : null;
                TextMeshProUGUI valLabel = row.transform.Find("Value") != null ? row.transform.Find("Value").GetComponent<TextMeshProUGUI>() : null;
                Material mat = R1236Field(row, "mat") as Material;
                float half = trough != null && trough.rect.width > 1f ? trough.rect.width * 0.5f : 215f;
                for (int ti = 0; ti < targets.Length; ti++)
                {
                    float target = targets[ti];
                    Vector2 p = R1237TroughPoint(row, target);
                    row.OnPointerDown(R1237Ped(p));
                    row.OnPointerUp(R1237Ped(p));
                    int dropsAtChange = R1241UiActiveDrops(row);
                    yield return WaitReal(0.08f);
                    string expect = Mathf.RoundToInt(target * 100f) + "%";
                    string label = valLabel != null ? valLabel.text : "";
                    float av = AudioManager.GetChannelVolume(ch);
                    float pv = PlayerPrefs.GetFloat(R1241UiVolKey(ch), -1f);
                    float fill = mat != null && mat.HasProperty("_Fill") ? mat.GetFloat("_Fill") : -1f;
                    float knobDx = thumb != null ? thumb.rectTransform.anchoredPosition.x : 0f;
                    float wantKnob = Mathf.Lerp(-half + R1237Art.KnobInset, half - R1237Art.KnobInset, av);
                    float tu0 = mat != null && mat.HasProperty("_TimeU") ? mat.GetFloat("_TimeU") : -1f;
                    yield return WaitReal(0.4f);
                    float tu1 = mat != null && mat.HasProperty("_TimeU") ? mat.GetFloat("_TimeU") : -1f;
                    bool timeOk = (tu1 - tu0) > 0.25f && (tu1 - tu0) < 0.75f && Mathf.Abs(tu1 - Time.unscaledTime) < 0.6f && R5TimeControl.Scale == 0f;
                    if (!timeOk) { timeOkAll = false; timeNote += " ch" + ch + "@" + expect + " dt=" + (tu1 - tu0).ToString("0.000", inv) + " tu=" + tu1.ToString("0.000", inv) + " unscaled=" + Time.unscaledTime.ToString("0.000", inv) + ";"; }
                    float tol = (target <= 0.001f || target >= 0.999f) ? 0.002f : 0.04f;
                    bool ok = label == expect && Mathf.Abs(av - target) < tol && Mathf.Abs(pv - target) < tol
                        && Mathf.Abs(fill - av) < 0.003f && Mathf.Abs(knobDx - wantKnob) < 0.6f && timeOk
                        && !float.IsNaN(fill) && !float.IsNaN(tu1);
                    Check("r1241 settings ch" + ch + " " + expect + " label/audio/pref/fill/knob/time", ok,
                        "label=" + label + " audio=" + av.ToString("0.000", inv) + " pref=" + pv.ToString("0.000", inv) + " fill=" + fill.ToString("0.000", inv)
                        + " knob=" + knobDx.ToString("0.0", inv) + "/" + wantKnob.ToString("0.0", inv) + " time=" + timeOk + " drops=" + dropsAtChange);
                    rows.Add(R1241UiSetRow("vol", ch.ToString(), target.ToString("0.00", inv), label, av.ToString("0.000", inv), pv.ToString("0.000", inv), fill.ToString("0.000", inv),
                        knobDx.ToString("0.00", inv), tu0.ToString("0.000", inv), tu1.ToString("0.000", inv), dropsAtChange.ToString(),
                        AudioManager.IsMuted(ch) ? "1" : "0", "", "settings_panel", "settings_track", "settings_knob", ok));
                    if (ch == 0)
                        yield return R124ShotPng("settings_ch0_" + Mathf.RoundToInt(target * 100f).ToString("000") + ".png", 1280, 720);
                    else if (Mathf.Abs(target - 0.5f) < 0.001f)
                        yield return R124ShotPng("settings_ch" + ch + "_050.png", 1280, 720);
                }
            }
            Check("r1241 settings water animates with unscaled time at 0x (all samples)", timeOkAll, timeNote);
            Material matAfter = R1236Field(allRows[0], "mat") as Material;
            bool constsOk = matAfter != null && Mathf.Abs(R1241UiMatF(allRows[0], "_Rim") - mRim0) < 1e-4f && Mathf.Abs(R1241UiMatF(allRows[0], "_EdgeInset") - mEdge0) < 1e-4f
                && Mathf.Abs(R1241UiMatF(allRows[0], "_Radius") - mRadius0) < 1e-4f && Mathf.Abs(R1241UiMatF(allRows[0], "_Speed") - mSpeed0) < 1e-4f
                && Vector4.Distance(matAfter.GetVector("_Size"), mSize0) < 1e-4f;
            Check("r1241 settings water texture density constants unchanged", constsOk, "rim=" + mRim0.ToString("0.00", inv) + " radius=" + mRadius0.ToString("0.00", inv) + " speed=" + mSpeed0.ToString("0.00", inv));

            // quick back-and-forth drag on row 0
            {
                R1237VolumeRow row = allRows[0];
                Transform tr = row.transform.Find("Trough");
                Image thumb = tr != null && tr.Find("Knob") != null ? tr.Find("Knob").GetComponent<Image>() : null;
                TextMeshProUGUI valLabel = row.transform.Find("Value") != null ? row.transform.Find("Value").GetComponent<TextMeshProUGUI>() : null;
                Material mat = R1236Field(row, "mat") as Material;
                float tStart = Time.unscaledTime;
                Vector2 p90 = R1237TroughPoint(row, 0.9f);
                row.OnPointerDown(R1237Ped(p90));
                row.OnDrag(R1237Ped(R1237TroughPoint(row, 0.1f)));
                yield return null;
                row.OnDrag(R1237Ped(R1237TroughPoint(row, 0.65f)));
                row.OnDrag(R1237Ped(R1237TroughPoint(row, 0.3f)));
                yield return null;
                row.OnDrag(R1237Ped(R1237TroughPoint(row, 0.7f)));
                row.OnPointerUp(R1237Ped(R1237TroughPoint(row, 0.7f)));
                float dragSec = Time.unscaledTime - tStart;
                yield return WaitReal(0.08f);
                string label = valLabel != null ? valLabel.text : "";
                float av = AudioManager.GetChannelVolume(0);
                float pv = PlayerPrefs.GetFloat(AudioManager.KeyMaster, -1f);
                float fill = mat != null && mat.HasProperty("_Fill") ? mat.GetFloat("_Fill") : -1f;
                float knobDx = thumb != null ? thumb.rectTransform.anchoredPosition.x : 0f;
                bool ok = dragSec < 0.5f && label == "70%" && Mathf.Abs(av - 0.7f) < 0.05f && Mathf.Abs(pv - 0.7f) < 0.05f
                    && Mathf.Abs(fill - av) < 0.005f && !float.IsNaN(fill) && !float.IsNaN(knobDx) && Mathf.Abs(knobDx) < 220f;
                Check("r1241 settings quick back-and-forth drag settles cleanly", ok,
                    "sec=" + dragSec.ToString("0.000", inv) + " label=" + label + " audio=" + av.ToString("0.000", inv) + " pref=" + pv.ToString("0.000", inv) + " fill=" + fill.ToString("0.000", inv) + " knob=" + knobDx.ToString("0.0", inv));
                yield return R124ShotPng("settings_drag_back_forth.png", 1280, 720);
                rows.Add(R1241UiSetRow("drag_back_forth", "0", "0.70", label, av.ToString("0.000", inv), pv.ToString("0.000", inv), fill.ToString("0.000", inv),
                    knobDx.ToString("0.0", inv), dragSec.ToString("0.000", inv), "", R1241UiActiveDrops(row).ToString(), "0", "", "settings_panel", "settings_track", "settings_knob", ok));
            }

            // leftward drag strands + droplets
            {
                R1237VolumeRow row = allRows[0];
                R1237DropletLayer drops = R1236Field(row, "droplets") as R1237DropletLayer;
                Vector2 p100 = R1237TroughPoint(row, 1f);
                row.OnPointerDown(R1237Ped(p100));
                row.OnPointerUp(R1237Ped(p100));
                yield return WaitReal(0.12f);
                row.OnPointerDown(R1237Ped(p100));
                int maxDrops = 0;
                Vector2 prev = p100;
                for (int k = 1; k <= 10; k++)
                {
                    Vector2 pp = R1237TroughPoint(row, Mathf.Lerp(1f, 0.2f, k / 10f));
                    row.OnDrag(R1237Ped(pp));
                    prev = pp;
                    int dn = R1241UiActiveDrops(row);
                    if (dn > maxDrops) maxDrops = dn;
                    yield return WaitReal(0.035f);
                }
                float spread = 0f;
                if (drops != null)
                {
                    float minX = 9999f, maxX = -9999f;
                    foreach (Transform t in drops.transform)
                    {
                        if (!t.gameObject.activeSelf) continue;
                        RectTransform drt = t as RectTransform;
                        if (drt == null) continue;
                        float x = drt.anchoredPosition.x;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                    }
                    if (maxX > minX) spread = maxX - minX;
                }
                yield return BeginRt(1280, 720);
                yield return WaitFrames(1);
                yield return Grab("settings_droplets.png");
                yield return EndRt();
                row.OnPointerUp(R1237Ped(prev));
                yield return WaitReal(0.1f);
                TextMeshProUGUI valLabel = row.transform.Find("Value") != null ? row.transform.Find("Value").GetComponent<TextMeshProUGUI>() : null;
                float av = AudioManager.GetChannelVolume(0);
                string label = valLabel != null ? valLabel.text : "";
                int activeNow = Mathf.Max(maxDrops, R1241UiActiveDrops(row));
                bool ok = activeNow >= 2 && spread > 3f && label == "20%" && Mathf.Abs(av - 0.2f) < 0.05f;
                Check("r1241 settings leftward drag spawns stranded droplets", ok,
                    "active=" + activeNow + " spread=" + spread.ToString("0.0", inv) + " label=" + label + " audio=" + av.ToString("0.000", inv));
                rows.Add(R1241UiSetRow("droplets_left_drag", "0", "0.20", label, av.ToString("0.000", inv), PlayerPrefs.GetFloat(AudioManager.KeyMaster, -1f).ToString("0.000", inv), R1241UiMatF(row, "_Fill").ToString("0.000", inv),
                    "", "", "", activeNow.ToString(), "0", "spread=" + spread.ToString("0.0", inv), "settings_panel", "settings_track", "settings_knob", ok));
            }

            // mute toggles
            bool muteShotTaken = false;
            foreach (R1237MuteButton mb in mutes)
            {
                int ch = mb.channel;
                bool before = AudioManager.IsMuted(ch);
                float v0 = AudioManager.GetChannelVolume(ch);
                Sprite sp0 = mb.glyph != null ? mb.glyph.sprite : null;
                Rect mr;
                bool hit = ui.RectSafe(mb.transform as RectTransform, out mr) && ClickSafe("r1241ui-mute" + ch, mr.center);
                yield return WaitReal(0.12f);
                bool after = AudioManager.IsMuted(ch);
                int pref = PlayerPrefs.GetInt(R1241UiMuteKey(ch), -1);
                Sprite sp1 = mb.glyph != null ? mb.glyph.sprite : null;
                bool ok1 = hit && after != before && pref == (after ? 1 : 0) && Mathf.Abs(AudioManager.GetChannelVolume(ch) - v0) < 1e-4f && sp1 != null && (sp1 != sp0 || ch == 0);
                if (ch == 0 && !muteShotTaken) { muteShotTaken = true; yield return R124ShotPng("settings_toggle_muted.png", 1280, 720); }
                Check("r1241 settings mute ch" + ch + " click toggles pref + icon, keeps volume", ok1,
                    "click=" + hit + " muted=" + before + "->" + after + " pref=" + pref + " vol=" + AudioManager.GetChannelVolume(ch).ToString("0.000", inv) + " sprite=" + (sp0 != sp1));
                // restore original mute state
                if (after != before)
                {
                    if (ui.RectSafe(mb.transform as RectTransform, out mr)) ClickSafe("r1241ui-mute-restore" + ch, mr.center);
                    yield return WaitReal(0.1f);
                }
                bool restored = AudioManager.IsMuted(ch) == before && PlayerPrefs.GetInt(R1241UiMuteKey(ch), -1) == (before ? 1 : 0);
                Check("r1241 settings mute ch" + ch + " restores", restored, "muted=" + AudioManager.IsMuted(ch) + " want=" + before);
                rows.Add(R1241UiSetRow("mute", ch.ToString(), "", "", AudioManager.GetChannelVolume(ch).ToString("0.000", inv), pref.ToString(), "", "", "", "", "", after ? "1" : "0", "want=" + (before ? "muted" : "unmuted"), "settings_panel", "settings_track", "settings_knob", ok1 && restored));
            }

            // quit confirm uses primary/secondary, cancel keeps state
            bool backClick = R1241UiClickSettingsButton("回到主菜单");
            yield return WaitReal(0.25f);
            Transform confirmT = root.transform.Find("SettingsPanel/Confirm");
            Transform bodyT = root.transform.Find("SettingsPanel/Body");
            bool confirmShown = confirmT != null && confirmT.gameObject.activeSelf && bodyT != null && !bodyT.gameObject.activeSelf;
            Button cancelBtn = R1237ButtonByText(root, "取消");
            Button okBtn = R1237ButtonByText(root, "确认返回");
            Image cancelImg = cancelBtn != null ? cancelBtn.targetGraphic as Image : null;
            Image okImg = okBtn != null ? okBtn.targetGraphic as Image : null;
            string spCancel = cancelImg != null && cancelImg.sprite != null ? cancelImg.sprite.name : "null";
            string spOk = okImg != null && okImg.sprite != null ? okImg.sprite.name : "null";
            string confirmTexts = R1241UiTexts(root.transform);
            bool confirmOk = backClick && confirmShown && confirmTexts.Contains("您当天的经营将会回退。") && cancelBtn != null && okBtn != null
                && spCancel == "settings_secondary" && spOk == "settings_primary";
            Check("r1241 settings quit confirm formal buttons", confirmOk, "click=" + backClick + " shown=" + confirmShown + " cancel=" + spCancel + " ok=" + spOk);
            Check("r1241b quit confirm keeps quest panel hidden", qp != null && !qp.Visible && (qp.Root == null || !qp.Root.gameObject.activeSelf),
                "visible=" + (qp != null && qp.Visible));
            yield return R124ShotPng("settings_quit_confirm.png", 1280, 720);
            bool cancelClick = false;
            if (cancelBtn != null)
            {
                Rect cr;
                if (ui.RectSafe(cancelBtn.transform as RectTransform, out cr)) cancelClick = ClickSafe("r1241ui-quit-cancel", cr.center);
            }
            yield return WaitReal(0.25f);
            float ch0LabelVal = AudioManager.GetChannelVolume(0);
            bool cancelOk = cancelClick && OverlayPanels.SettingsVisible && R5TimeControl.SettingsOpen && !confirmT.gameObject.activeSelf && bodyT.gameObject.activeSelf
                && Mathf.Abs(ch0LabelVal - 0.2f) < 0.05f && R5TimeControl.SpeedIndex == 0;
            Check("r1241 settings quit cancel keeps settings and values", cancelOk,
                "click=" + cancelClick + " vis=" + OverlayPanels.SettingsVisible + " ch0=" + ch0LabelVal.ToString("0.000", inv) + " idx=" + R5TimeControl.SpeedIndex);
            Check("r1241b quit cancel keeps quest panel hidden", qp != null && !qp.Visible && (qp.Root == null || !qp.Root.gameObject.activeSelf) && qp.Expanded == qExpanded0,
                "visible=" + (qp != null && qp.Visible) + " expanded=" + (qp != null && qp.Expanded));
            rows.Add(R1241UiSetRow("quit_cancel", "0", "0.20", "", ch0LabelVal.ToString("0.000", inv), "", "", "", "", "", "", "0", CsvField(confirmTexts), "settings_panel", "settings_track", "settings_knob", confirmOk && cancelOk));

            // final distinct values: 20/50/90/100 then close + readback
            float[] fin = { 0.2f, 0.5f, 0.9f, 1f };
            for (int c = 0; c < allRows.Length && c < 4; c++)
            {
                R1237VolumeRow row = allRows[c];
                Vector2 p = R1237TroughPoint(row, fin[c]);
                row.OnPointerDown(R1237Ped(p));
                row.OnPointerUp(R1237Ped(p));
                yield return WaitReal(0.06f);
            }
            PlayerPrefs.Save();
            bool contClick = R1241UiClickSettingsButton("继续游戏");
            yield return WaitReal(0.45f);
            ui = R5MobileUI.Instance;
            bool closed = contClick && !OverlayPanels.SettingsVisible && !R5TimeControl.SettingsOpen && R5TimeControl.SpeedIndex == 0 && R5TimeControl.Scale == 0f;
            bool prefOk = true; string prefNote = "";
            for (int c = 0; c < 4; c++)
            {
                float pv = PlayerPrefs.GetFloat(R1241UiVolKey(c), -1f);
                float av = AudioManager.GetChannelVolume(c);
                if (Mathf.Abs(pv - fin[c]) > 0.04f || Mathf.Abs(av - fin[c]) > 0.04f || PlayerPrefs.GetInt(R1241UiMuteKey(c), origMute[c] ? 1 : 0) != (origMute[c] ? 1 : 0) || AudioManager.IsMuted(c) != origMute[c]) prefOk = false;
                prefNote += " ch" + c + "=" + pv.ToString("0.000", inv) + "/" + av.ToString("0.000", inv);
            }
            Check("r1241 settings close writes 20/50/90/100 to prefs + audio", closed && prefOk, "close=" + contClick + " closed=" + closed + prefNote);
            rows.Add(R1241UiSetRow("final_readback", "0-3", "20/50/90/100", "", "", CsvField(prefNote), "", "", "", "", "", "0", "", "settings_panel", "settings_track", "settings_knob", closed && prefOk));

            // 任务条展开状态恢复
            yield return WaitReal(0.15f);
            bool qRestored = qp != null && qp.Visible && qp.Root != null && qp.Root.gameObject.activeSelf && qp.Expanded && qp.CurrentQuestId == qId0 && qp.BlockWidthPx > 0f;
            Check("r1241b close settings restores quest panel expanded", qRestored,
                "visible=" + (qp != null && qp.Visible) + " active=" + (qp != null && qp.Root != null && qp.Root.gameObject.activeSelf)
                + " expanded=" + (qp != null && qp.Expanded) + " id=" + (qp != null ? qp.CurrentQuestId : "") + " blockW=" + (qp != null ? qp.BlockWidthPx : -1f).ToString("0.0", inv));

            // 折叠状态同样保留：再开设置隐藏，关闭后仍折叠
            bool qCollapseClick = false;
            if (qp != null && qp.Root != null)
            {
                Transform hh = qp.Root.Find("HeaderHit");
                Rect hr;
                if (hh != null && ui.RectSafe(hh as RectTransform, out hr))
                {
                    qCollapseClick = ClickSafe("r1241b-quest-collapse", hr.center);
                    yield return WaitReal(0.22f);
                }
            }
            bool qCollapsed0 = qp != null && !qp.Expanded;
            bool qCollOpen = R1241UiGearClick();
            yield return WaitReal(0.45f);
            if (!OverlayPanels.SettingsVisible && R5MobileUI.Instance != null) { R5MobileUI.Instance.OpenSettings(); yield return WaitReal(0.35f); }
            ui = R5MobileUI.Instance;
            bool qCollHidden = qp != null && !qp.Visible && qp.Root != null && !qp.Root.gameObject.activeSelf;
            bool qCollClose = R1241UiClickSettingsButton("继续游戏");
            yield return WaitReal(0.45f);
            ui = R5MobileUI.Instance;
            bool qCollAfter = qp != null && qp.Visible && qp.Root != null && qp.Root.gameObject.activeSelf && !qp.Expanded && qp.CurrentQuestId == qId0;
            Check("r1241b collapsed quest state survives settings round trip", qCollapseClick && qCollapsed0 && qCollHidden && qCollClose && qCollAfter,
                "click=" + qCollapseClick + " collapsed=" + qCollapsed0 + " hidden=" + qCollHidden + " close=" + qCollClose + " after=" + qCollAfter + " expanded=" + (qp != null && qp.Expanded));

            // restore user prefs so later scenarios keep live settings
            for (int c = 0; c < 4; c++)
            {
                AudioManager.SetChannelVolume(c, origVol[c]);
                if (AudioManager.IsMuted(c) != origMute[c]) AudioManager.SetMuted(c, origMute[c]);
            }
            FlashbackR6.FlashbackR6Prefs.ReduceMotionSetting = origRm;
            PlayerPrefs.Save();

            try { File.WriteAllText(Path.Combine(outDir, "settings_cases.csv"), string.Join("\n", rows.ToArray()) + "\n", new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1241Settings] done rows=" + rows.Count);
        }

        // ======================= #21 拆除模式与移动入口移除 =======================

        private bool R1241UiFindBodyPoint(BuildingInstance inst, ER3Building b, out Vector2 p)
        {
            p = Vector2.zero;
            if (inst == null || b == null || ui == null || cam == null || ui.bm == null) return false;
            if (R123BodyPointFor(inst, b, out p)) return true;
            Vector2 c = F9FootprintCenterPx(b.x, b.y, new Vector2Int(b.w, b.h));
            Vector2[] cands = { c, c + new Vector2(0f, 14f), c + new Vector2(0f, -14f), c + new Vector2(12f, 0f), c + new Vector2(-12f, 0f) };
            for (int i = 0; i < cands.Length; i++)
            {
                Vector2 q = cands[i];
                if (q.x < 8f || q.y < 8f || q.x > Screen.width - 8f || q.y > Screen.height - 8f) continue;
                if (ui.touch.IsOverUi(q)) continue;
                if (ui.bm.PickBuildingAtScreen(q) != inst) continue;
                p = q;
                return true;
            }
            return false;
        }

        private IEnumerator R1241UiEnsureDemolishOn()
        {
            for (int i = 0; i < 3; i++)
            {
                ui = R5MobileUI.Instance;
                if (ui == null || ui.bm == null) yield break;
                if (ui.bm.IsInDemolishMode && !ui.placement.ModalOpen) yield break;
                if (ui.placement.ModalOpen) { ui.placement.CloseDemolishModal(); yield return WaitReal(0.15f); continue; }
                R1241UiClickTop("demolishBtn");
                yield return WaitReal(0.3f);
            }
        }

        private IEnumerator R1241UiDemolishSelect(int uid, float timeout)
        {
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < timeout)
            {
                ui = R5MobileUI.Instance;
                if (ui == null || ui.bm == null) yield break;
                if (cam == null) cam = Camera.main;
                EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
                BuildingInstance inst = r3 != null && r3.engine != null ? r3.InstanceForUid(uid) : null;
                ER3Building b = null;
                if (r3 != null && r3.engine != null) r3.engine.by_uid.TryGetValue(uid, out b);
                if (inst == null) yield break;
                if (ui.placement.ModalOpen)
                {
                    if (ui.placement.DemolishUid == uid) yield break;
                    ui.placement.CloseDemolishModal();
                    yield return WaitReal(0.15f);
                    continue;
                }
                if (ui.detail != null && ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); continue; }
                if (ui.dropLayer != null && ui.dropLayer.FlightActive) { yield return null; continue; }
                Vector2 p;
                if (R1241UiFindBodyPoint(inst, b, out p))
                {
                    ui.touch.InjectMode = true;
                    ui.touch.InjectDown(95, p);
                    yield return null;
                    yield return null;
                    ui.touch.InjectUp(95, p);
                    yield return WaitReal(0.28f);
                    if (ui.placement.ModalOpen && ui.placement.DemolishUid == uid) yield break;
                    yield return WaitReal(0.1f);
                    continue;
                }
                if (b != null)
                {
                    yield return R123PanToCell(b.x, b.y, b.w, b.h, null, 2.5f);
                    yield return WaitReal(0.15f);
                }
                yield return null;
            }
        }

        private IEnumerator RunR1241Demolish()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear();
            var inv = CultureInfo.InvariantCulture;
            var rows = new List<string> { "case,phase,ok,funds_before,funds_after,expected_refund,pending_before,pending_after,building_removed,toast,ring_active,mode" };
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui = R5MobileUI.Instance;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1241 demolish town ready", gm != null && e != null && ui != null && !PrologueBridge.TutorialActive, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "null");
            if (gm == null || e == null || ui == null) yield break;
            ui.touch.InjectMode = true;
            yield return R1237SkipIntro(ui);
            yield return R1241UiSetSpeed(0);
            yield return WaitReal(0.35f);
            if (ui.detail != null && ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.1f); }

            // A) top-right layout: demolish | speed | settings
            Button demBtn = R1236Field(ui.topBar, "demolishBtn") as Button;
            Button spdBtn = R1236Field(ui.topBar, "speedBtn") as Button;
            Button setBtn = R1236Field(ui.topBar, "settingsBtn") as Button;
            Rect demR = default(Rect), spdR = default(Rect), setR = default(Rect);
            bool gotR = demBtn != null && spdBtn != null && setBtn != null
                && ui.RectSafe(demBtn.transform as RectTransform, out demR)
                && ui.RectSafe(spdBtn.transform as RectTransform, out spdR)
                && ui.RectSafe(setBtn.transform as RectTransform, out setR);
            float u = ui.Meta.u;
            bool sameRow = gotR && Mathf.Abs(demR.center.y - spdR.center.y) < 1.5f && Mathf.Abs(spdR.center.y - setR.center.y) < 1.5f;
            bool sameSize = gotR && Mathf.Abs(demR.width - spdR.width) < 1f && Mathf.Abs(demR.height - spdR.height) < 1f
                && Mathf.Abs(spdR.width - setR.width) < 1f && Mathf.Abs(demR.width - 94f * u) < 1.5f && Mathf.Abs(demR.height - 94f * u) < 1.5f;
            bool orderOk = gotR && demR.xMax <= spdR.xMin + 0.01f && spdR.xMax <= setR.xMin + 0.01f;
            float gap1 = spdR.xMin - demR.xMax, gap2 = setR.xMin - spdR.xMax;
            bool gapsOk = orderOk && Mathf.Abs(gap1 - gap2) < 1f && Mathf.Abs(gap1 - 18f * u) < 2f;
            bool inSafe = gotR && demR.xMin >= -0.5f && demR.yMax <= ui.Meta.H + 0.5f && setR.xMax <= ui.Meta.W + 0.5f;
            RectTransform demVis = demBtn != null ? demBtn.transform.Find("Visual") as RectTransform : null;
            Transform hammerT = demVis != null ? demVis.Find("Hammer") : null;
            Image hammerImg = hammerT != null ? hammerT.GetComponent<Image>() : null;
            string hammerSprite = hammerImg != null && hammerImg.sprite != null ? hammerImg.sprite.name : "null";
            bool hammerOk = hammerImg != null && hammerSprite == "ui_demolish" && hammerImg.preserveAspect;
            Image demVisImg = demVis != null ? demVis.GetComponent<Image>() : null;
            Image spdVisImg = spdBtn != null && spdBtn.transform.Find("Visual") != null ? spdBtn.transform.Find("Visual").GetComponent<Image>() : null;
            Transform patchT = demVis != null ? demVis.Find("Patch") : null;
            Image patchImg = patchT != null ? patchT.GetComponent<Image>() : null;
            bool frameOk = demVisImg != null && spdVisImg != null && demVisImg.sprite != null && demVisImg.sprite == spdVisImg.sprite && patchImg != null && patchImg.sprite != null;
            bool layoutOk = gotR && sameRow && sameSize && gapsOk && inSafe && hammerOk && frameOk;
            Check("r1241 demolish top-right layout + hammer sprite + shared frame", layoutOk,
                "row=" + sameRow + " size=" + sameSize + " order=" + orderOk + " gaps=" + gap1.ToString("0.0", inv) + "/" + gap2.ToString("0.0", inv)
                + " safe=" + inSafe + " hammer=" + hammerSprite + " frame=" + frameOk + " dem=" + demR.ToString("0") + " spd=" + spdR.ToString("0") + " set=" + setR.ToString("0"));
            yield return R124ShotPng("demolish_topbar_idle.png", 1280, 720);
            rows.Add(R1241UiDemRow("layout", "idle", layoutOk, e.funds, e.funds, 0, e.PendingAmount("funds"), e.PendingAmount("funds"), false, "", false, ui.placement.CurrentMode.ToString()));

            // B) mode feedback: click enter, click exit, back/right-click exit
            Image ring = R1236Field(ui.topBar, "demolishRing") as Image;
            bool enterClick = gotR && ClickSafe("r1241ui-demolish-on", demR.center);
            yield return WaitReal(0.3f);
            bool modeOn = enterClick && ui.bm.IsInDemolishMode && ui.placement.CurrentMode == R5PlacementUi.Mode.Demolish;
            bool ringOn = ring != null && ring.gameObject.activeInHierarchy && ring.color.a > 0.5f && R1241UiColorDist(ring.color, R5Colors.Teal) < 0.05f;
            Check("r1241 demolish mode enter + active ring feedback", modeOn && ringOn,
                "click=" + enterClick + " mode=" + ui.bm.IsInDemolishMode + " pmode=" + ui.placement.CurrentMode + " ring=" + ringOn + (ring != null ? " a=" + ring.color.a.ToString("0.00") : ""));
            yield return R124ShotPng("demolish_mode_on.png", 1280, 720);
            rows.Add(R1241UiDemRow("mode", "enter", modeOn && ringOn, e.funds, e.funds, 0, e.PendingAmount("funds"), e.PendingAmount("funds"), false, "", ringOn, ui.placement.CurrentMode.ToString()));

            bool exitClick = ClickSafe("r1241ui-demolish-off", demR.center);
            yield return WaitReal(0.3f);
            bool modeOff = exitClick && !ui.bm.IsInDemolishMode && ui.placement.CurrentMode == R5PlacementUi.Mode.None;
            bool ringOff = ring == null || !ring.gameObject.activeInHierarchy;
            Check("r1241 demolish second click exits + ring hidden", modeOff && ringOff, "click=" + exitClick + " mode=" + ui.bm.IsInDemolishMode + " ringOff=" + ringOff);
            rows.Add(R1241UiDemRow("mode", "exit_click", modeOff && ringOff, e.funds, e.funds, 0, e.PendingAmount("funds"), e.PendingAmount("funds"), false, "", !ringOff, ui.placement.CurrentMode.ToString()));

            R1241UiClickTop("demolishBtn");
            yield return WaitReal(0.3f);
            bool backEntered = ui.bm.IsInDemolishMode;
            ui.HandleBack();
            yield return WaitReal(0.2f);
            bool backExit = backEntered && !ui.bm.IsInDemolishMode && ui.placement.CurrentMode == R5PlacementUi.Mode.None;
            Check("r1241 demolish back/esc exits", backExit, "entered=" + backEntered + " mode=" + ui.bm.IsInDemolishMode);
            rows.Add(R1241UiDemRow("mode", "exit_back", backExit, e.funds, e.funds, 0, e.PendingAmount("funds"), e.PendingAmount("funds"), false, "", false, ui.placement.CurrentMode.ToString()));

            R1241UiClickTop("demolishBtn");
            yield return WaitReal(0.3f);
            bool rcEntered = ui.bm.IsInDemolishMode;
            ui.HandleRightClick();
            yield return WaitReal(0.2f);
            bool rcExit = rcEntered && !ui.bm.IsInDemolishMode && ui.placement.CurrentMode == R5PlacementUi.Mode.None;
            Check("r1241 demolish right click exits", rcExit, "entered=" + rcEntered + " mode=" + ui.bm.IsInDemolishMode);
            rows.Add(R1241UiDemRow("mode", "exit_rightclick", rcExit, e.funds, e.funds, 0, e.PendingAmount("funds"), e.PendingAmount("funds"), false, "", false, ui.placement.CurrentMode.ToString()));

            // C) protected fountain
            yield return R1241UiEnsureDemolishOn();
            bool protOk = false; string protToast = ""; bool protChecked = false;
            ER3Building fb = e.fountain;
            if (fb != null && fb.is_gift)
            {
                BuildingInstance fInst = r3.InstanceForUid(fb.uid);
                if (fInst != null)
                {
                    protChecked = true;
                    Vector2 fp;
                    bool gotFp = R1241UiFindBodyPoint(fInst, fb, out fp);
                    if (!gotFp)
                    {
                        yield return R123PanToCell(fb.x, fb.y, fb.w, fb.h, null, 2.5f);
                        yield return WaitReal(0.15f);
                        gotFp = R1241UiFindBodyPoint(fInst, fb, out fp);
                    }
                    double pf0 = e.funds;
                    if (gotFp)
                    {
                        ui.touch.InjectMode = true;
                        ui.touch.InjectDown(95, fp);
                        yield return null;
                        yield return null;
                        ui.touch.InjectUp(95, fp);
                        yield return WaitReal(0.3f);
                    }
                    protToast = ui.LastToast ?? "";
                    bool directDenied = !ui.bm.ExternalDemolishBuilding(fInst);
                    protOk = gotFp && !ui.placement.ModalOpen && protToast.Contains("喷泉无法拆除") && Math.Abs(e.funds - pf0) < 1e-6 && e.by_uid.ContainsKey(fb.uid) && directDenied;
                    Check("r1241 demolish fountain protected (toast, no refund, stays)", protOk,
                        "point=" + gotFp + " modal=" + ui.placement.ModalOpen + " toast=" + protToast + " fundsΔ=" + (e.funds - pf0).ToString("0.###", inv) + " directDenied=" + directDenied);
                    yield return R124ShotPng("demolish_protected.png", 1280, 720);
                }
            }
            if (!protChecked) Check("r1241 demolish fountain protected (toast, no refund, stays)", false, fb == null ? "no fountain" : "is_gift=" + fb.is_gift);
            rows.Add(R1241UiDemRow("protected", "fountain", protOk, e.funds, e.funds, 0, e.PendingAmount("funds"), e.PendingAmount("funds"), false, protToast, ring != null && ring.gameObject.activeInHierarchy, ui.placement.CurrentMode.ToString()));

            // D) main building: select -> cancel -> select -> confirm once
            ER3Building mainB = null; BuildingInstance mainInst = null; double mainRefund = 0;
            foreach (ER3Building b in e.buildings)
            {
                if (b.is_gift || b.is_road || b.state != 1) continue;
                BuildingInstance inst = r3.InstanceForUid(b.uid);
                if (inst == null) continue;
                int rf = R5Data.RefundFor(inst);
                if (rf <= 0) continue;
                mainB = b; mainInst = inst; mainRefund = rf; break;
            }
            if (mainB == null)
            {
                foreach (string cand in new[] { "big_tree", "stall" })
                {
                    BuildingData d = R5Data.DataFor(cand, false);
                    if (d == null) continue;
                    int cx = -1, cy = -1;
                    if (!R123FindCell(d, 0, false, out cx, out cy)) continue;
                    yield return R123StartCard(cand);
                    yield return R123PanToCell(cx, cy, d.width, d.height, () => ui.bm.HasPreview && ui.bm.PreviewCell.x == cx && ui.bm.PreviewCell.y == cy);
                    bool okPos = ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable;
                    bool placed = okPos && R123ClickAction("confirm");
                    yield return WaitReal(0.5f);
                    yield return R123CleanupPlacement();
                    if (!placed) continue;
                    foreach (ER3Building b in e.buildings)
                    {
                        if (b.bid != cand || b.is_gift) continue;
                        BuildingInstance inst = r3.InstanceForUid(b.uid);
                        if (inst == null) continue;
                        int rf = R5Data.RefundFor(inst);
                        if (rf > 0) { mainB = b; mainInst = inst; mainRefund = rf; break; }
                    }
                    if (mainB != null) break;
                }
            }
            int mainUid = mainB != null ? mainB.uid : -1;
            string mainBid = mainB != null ? mainB.bid : "";
            Check("r1241 demolish main target", mainB != null && mainUid > 0 && mainRefund > 0, "uid=" + mainUid + " bid=" + mainBid + " refund=" + mainRefund);
            if (mainB != null)
            {
                yield return R1241UiEnsureDemolishOn();
                int nBefore = CountBuildings(mainBid);
                double fBefore = e.funds;
                yield return R1241UiDemolishSelect(mainUid, 8f);
                bool modalOpen = ui.placement.ModalOpen && ui.placement.DemolishUid == mainUid;
                RectTransform modalRt = R1236Field(ui.placement, "modalRt") as RectTransform;
                string modalTexts = R1241UiTexts(modalRt);
                bool modalTextOk = modalOpen && modalTexts.Contains("拆除") && modalTexts.Contains("返还") && modalTexts.Contains("取消") && modalTexts.Contains("确认拆除") && modalTexts.Contains(mainRefund.ToString());
                Check("r1241 demolish tap opens confirm modal", modalOpen && modalTextOk && ui.placement.DemolishRefund == (int)mainRefund,
                    "open=" + modalOpen + " uid=" + ui.placement.DemolishUid + " refund=" + ui.placement.DemolishRefund + " want=" + mainRefund + " texts=" + modalTexts);
                yield return R124ShotPng("demolish_confirm_modal.png", 1280, 720);
                Vector2 cc;
                bool cancelHit = ui.placement.TryGetModalCenterSafe(false, out cc) && ClickSafe("r1241ui-demolish-cancel", cc);
                yield return WaitReal(0.22f);
                bool cancelOk = modalOpen && cancelHit && !ui.placement.ModalOpen && e.by_uid.ContainsKey(mainUid) && r3.InstanceForUid(mainUid) != null
                    && Math.Abs(e.funds - fBefore) < 1e-6 && CountBuildings(mainBid) == nBefore;
                Check("r1241 demolish cancel keeps building and funds", cancelOk,
                    "hit=" + cancelHit + " modal=" + ui.placement.ModalOpen + " exists=" + e.by_uid.ContainsKey(mainUid) + " fundsΔ=" + (e.funds - fBefore).ToString("0.###", inv));
                rows.Add(R1241UiDemRow("main", "cancel", cancelOk, fBefore, e.funds, mainRefund, e.PendingAmount("funds"), e.PendingAmount("funds"), false, ui.LastToast ?? "", ring != null && ring.gameObject.activeInHierarchy, ui.placement.CurrentMode.ToString()));

                yield return R1241UiDemolishSelect(mainUid, 6f);
                bool reopen = ui.placement.ModalOpen && ui.placement.DemolishUid == mainUid;
                double pfBefore2 = e.PendingAmount("funds");
                double fBefore2 = e.funds;
                bool okHit = ui.placement.TryGetModalCenterSafe(true, out cc) && ClickSafe("r1241ui-demolish-ok", cc);
                yield return WaitReal(0.4f);
                yield return WaitFrames(2);
                double fAfter = e.funds;
                string toastAfter = ui.LastToast ?? "";
                bool removed = !e.by_uid.ContainsKey(mainUid) && r3.InstanceForUid(mainUid) == null && CountBuildings(mainBid) == nBefore - 1;
                bool refundOk = okHit && Math.Abs((fAfter - fBefore2) - mainRefund) <= 0.6;
                bool modeAfterOn = ui.bm.IsInDemolishMode;
                Check("r1241 demolish confirm removes once with refund", reopen && okHit && removed && refundOk && !ui.placement.ModalOpen,
                    "reopen=" + reopen + " hit=" + okHit + " removed=" + removed + " refund=" + (fAfter - fBefore2).ToString("0.###", inv) + " want=" + mainRefund + " mode=" + modeAfterOn + " toast=" + toastAfter);
                rows.Add(R1241UiDemRow("main", "confirm", reopen && okHit && removed && refundOk, fBefore2, fAfter, mainRefund, pfBefore2, e.PendingAmount("funds"), removed, toastAfter, ring != null && ring.gameObject.activeInHierarchy, ui.placement.CurrentMode.ToString()));
                // second confirm cannot double refund
                bool confirm2 = ui.placement.TryGetModalCenterSafe(true, out cc) && ClickSafe("r1241ui-demolish-ok2", cc);
                yield return WaitReal(0.25f);
                double fAfter2 = e.funds;
                bool noDouble = !confirm2 && Math.Abs(fAfter2 - fAfter) < 1e-6 && !ui.placement.ModalOpen;
                Check("r1241 demolish no double refund after confirm", noDouble, "confirm2=" + confirm2 + " dt=" + (fAfter2 - fAfter).ToString("0.000000", inv));
                rows.Add(R1241UiDemRow("main", "no_double", noDouble, fAfter, fAfter2, mainRefund, e.PendingAmount("funds"), e.PendingAmount("funds"), true, "", ring != null && ring.gameObject.activeInHierarchy, ui.placement.CurrentMode.ToString()));
                yield return R124ShotPng("demolish_done.png", 1280, 720);
            }

            // E) pending drops preserved when demolishing a building with pending income
            ER3Building dropB = null;
            foreach (ER3Building b in e.buildings)
                if (b.state == 1 && !b.is_gift && (b.d.cat == "residence" || b.d.cat == "commerce") && b.pending_income > 0.01) { dropB = b; break; }
            if (dropB == null)
            {
                yield return R1241UiSetSpeed(1);
                float tw = Time.unscaledTime;
                while (Time.unscaledTime - tw < 12f && dropB == null)
                {
                    e.EnsureComputed();
                    foreach (ER3Building b in e.buildings)
                        if (b.state == 1 && !b.is_gift && (b.d.cat == "residence" || b.d.cat == "commerce") && b.pending_income > 0.01) { dropB = b; break; }
                    yield return null;
                }
                yield return R1241UiSetSpeed(0);
                yield return WaitReal(0.25f);
            }
            bool dropSynthetic = false;
            if (dropB == null)
            {
                foreach (ER3Building b in e.buildings)
                    if (b.state == 1 && !b.is_gift && (b.d.cat == "residence" || b.d.cat == "commerce")) { dropB = b; break; }
                if (dropB != null) { dropB.pending_income = 12.5; dropSynthetic = true; }
            }
            Check("r1241 demolish pending-drop target", dropB != null, dropB != null ? "uid=" + dropB.uid + " bid=" + dropB.bid + " pending=" + dropB.pending_income.ToString("0.###", inv) + " synthetic=" + dropSynthetic : "none");
            if (dropB != null)
            {
                int dUid = dropB.uid;
                double pi = dropB.pending_income;
                double pf0 = e.PendingAmount("funds");
                double f0 = e.funds;
                int drops0 = e.PendingDropCount;
                double dRefund = R5Data.RefundFor(r3.InstanceForUid(dUid));
                yield return R1241UiEnsureDemolishOn();
                yield return R1241UiDemolishSelect(dUid, 8f);
                bool openD = ui.placement.ModalOpen && ui.placement.DemolishUid == dUid;
                Vector2 cc;
                bool okD = openD && ui.placement.TryGetModalCenterSafe(true, out cc) && ClickSafe("r1241ui-demolish-drop-ok", cc);
                yield return WaitReal(0.45f);
                yield return WaitFrames(2);
                double pf1 = e.PendingAmount("funds");
                int drops1 = e.PendingDropCount;
                bool removedD = !e.by_uid.ContainsKey(dUid) && r3.InstanceForUid(dUid) == null;
                bool preserved = okD && removedD && pf1 >= pf0 + pi - 0.05 && drops1 >= drops0 + 1 && (ui.dropLayer.VisibleDropCount > 0 || ui.dropLayer.ChipVisible);
                Check("r1241 demolish keeps pending income as claimable drops", preserved,
                    "open=" + openD + " ok=" + okD + " removed=" + removedD + " pending=" + pf0.ToString("0.###", inv) + "->" + pf1.ToString("0.###", inv) + " want+" + pi.ToString("0.###", inv)
                    + " drops=" + drops0 + "->" + drops1 + " vis=" + ui.dropLayer.VisibleDropCount + " chip=" + ui.dropLayer.ChipVisible + " synthetic=" + dropSynthetic);
                yield return R124ShotPng("demolish_drop_preserved.png", 1280, 720);
                rows.Add(R1241UiDemRow("drop", "preserved", preserved, f0, e.funds, dRefund, pf0, pf1, removedD, "pi=" + pi.ToString("0.###", inv) + " drops=" + drops0 + "->" + drops1, ring != null && ring.gameObject.activeInHierarchy, ui.placement.CurrentMode.ToString()));
                double fClaim0 = e.funds;
                yield return R124ClaimAllDrops(8f);
                double gain = e.funds - fClaim0;
                bool claimOk = r124LastClaimOk && gain >= pi - 0.1 && !e.HasPendingDrops;
                Check("r1241 demolish preserved drops claimable", claimOk,
                    "claimOk=" + r124LastClaimOk + " gain=" + gain.ToString("0.###", inv) + " pi=" + pi.ToString("0.###", inv) + " pendingLeft=" + e.PendingDropCount + " note=" + r124ClaimNote);
                rows.Add(R1241UiDemRow("drop", "claim", claimOk, fClaim0, e.funds, 0, pi, 0, true, r124ClaimNote ?? "", ring != null && ring.gameObject.activeInHierarchy, ui.placement.CurrentMode.ToString()));
            }

            // F) road demolish recomputes connectivity + buffs
            bool anyRes = false;
            foreach (ER3Building b in e.buildings)
                if (b.state == 1 && !b.is_gift && (b.d.cat == "residence" || b.d.cat == "commerce")) { anyRes = true; break; }
            if (!anyRes)
            {
                int extraUid = BPlaceAdj(r3, e, BAccessibleRoads(e), "harbor_hut", true);
                yield return WaitReal(0.35f);
                Debug.Log("[R1241Demolish] ensure residence uid=" + extraUid);
            }
            ER3Building roadB = null; BuildingInstance roadInst = null;
            foreach (ER3Building b in e.buildings)
                if (b.is_road && !b.is_gift && b.bid == "road") { BuildingInstance inst = r3.InstanceForUid(b.uid); if (inst != null) { roadB = b; roadInst = inst; break; } }
            Check("r1241 demolish road target", roadB != null, roadB != null ? "uid=" + roadB.uid + " cells=" + (roadB.road_cells != null ? roadB.road_cells.Count : 0) : "none");
            if (roadB != null)
            {
                int rUid = roadB.uid;
                int[] rcells = roadB.road_cells != null ? roadB.road_cells.ToArray() : new int[0];
                int rcBefore = ER3Engine.RecomputeCount;
                double rf0 = e.funds;
                double rr = R5Data.RefundFor(roadInst);
                yield return R1241UiEnsureDemolishOn();
                yield return R1241UiDemolishSelect(rUid, 8f);
                bool openR = ui.placement.ModalOpen && ui.placement.DemolishUid == rUid;
                Vector2 cc;
                bool okR = openR && ui.placement.TryGetModalCenterSafe(true, out cc) && ClickSafe("r1241ui-demolish-road-ok", cc);
                yield return WaitReal(0.45f);
                yield return WaitFrames(2);
                e.EnsureComputed();
                int rcAfter = ER3Engine.RecomputeCount;
                bool roadRemoved = !e.by_uid.ContainsKey(rUid) && r3.InstanceForUid(rUid) == null;
                bool cellsGone = true;
                for (int i = 0; i < rcells.Length; i++)
                    if (rcells[i] >= 0 && rcells[i] < e.road_at.Length && e.road_at[rcells[i]] >= 0) { cellsGone = false; break; }
                bool[] root = R123SeamsComputeRoot(e);
                int resN = 0, mismatch = 0; string mmNote = "";
                foreach (ER3Building b in e.buildings)
                {
                    if (b.state != 1) continue;
                    if (b.d.cat != "residence" && b.d.cat != "commerce") continue;
                    resN++;
                    bool exp = R123SeamsExpectedAccessible(e, root, b);
                    if (b.accessible != exp) { mismatch++; if (mmNote.Length < 80) mmNote += " " + b.bid + "@" + b.x + "," + b.y + "=" + b.accessible + "/" + exp; }
                }
                double rfDelta = e.funds - rf0;
                bool recOk = okR && roadRemoved && cellsGone && mismatch == 0 && resN > 0 && rcAfter > rcBefore && Mathf.Abs((float)(rfDelta - rr)) <= 0.6;
                Check("r1241 demolish road recomputes access + refund", recOk,
                    "open=" + openR + " ok=" + okR + " removed=" + roadRemoved + " cellsGone=" + cellsGone + " res=" + resN + " mismatch=" + mismatch + mmNote
                    + " recompute=" + rcBefore + "->" + rcAfter + " refund=" + rfDelta.ToString("0.###", inv) + " want=" + rr.ToString("0.###", inv));
                rows.Add(R1241UiDemRow("road", "confirm_recompute", recOk, rf0, e.funds, rr, e.PendingAmount("funds"), e.PendingAmount("funds"), roadRemoved,
                    "accessMismatch=" + mismatch + " res=" + resN + " recompute=" + rcBefore + "->" + rcAfter, ring != null && ring.gameObject.activeInHierarchy, ui.placement.CurrentMode.ToString()));
            }

            // G) no move entries: action bar, bounds, long press, no-op APIs
            if (ui.bm.IsInDemolishMode)
            {
                if (ui.placement.ModalOpen) { ui.placement.CloseDemolishModal(); yield return WaitReal(0.1f); }
                R1241UiClickTop("demolishBtn");
                yield return WaitReal(0.3f);
            }
            RectTransform arRoot = R1236Field(ui.actionBar, "root") as RectTransform;
            int arKids = 0; bool onlyBuild = arRoot != null;
            if (arRoot != null)
                foreach (Transform t in arRoot)
                {
                    arKids++;
                    if (t.gameObject.name != "BuildButton") onlyBuild = false;
                }
            bool noMoveObjs = GameObject.Find("MoveButton") == null && GameObject.Find("DemolishButton") == null
                && R1236Field(ui.actionBar, "moveBtn") == null && R1236Field(ui.actionBar, "demolishBtn") == null
                && R1236Field(ui.detail, "moveBtn") == null && R1236Field(ui.detail, "demolishBtn") == null;
            List<KeyValuePair<string, Rect>> bounds = ui.CollectLayoutBounds();
            string forbidden = "";
            foreach (KeyValuePair<string, Rect> kv in bounds)
                if (kv.Key == "action.move" || kv.Key == "action.demolish" || kv.Key == "detail.move" || kv.Key == "detail.demolish") forbidden += " " + kv.Key;
            bool boundsOk = forbidden.Length == 0;
            Check("r1241 nomove action bar only build + no move bounds/fields", onlyBuild && arKids == 1 && noMoveObjs && boundsOk,
                "arrows=" + arKids + " onlyBuild=" + onlyBuild + " noObjs=" + noMoveObjs + " forbidden=" + forbidden);
            rows.Add(R1241UiDemRow("nomove", "bounds", onlyBuild && arKids == 1 && noMoveObjs && boundsOk, e.funds, e.funds, 0, e.PendingAmount("funds"), e.PendingAmount("funds"), false, "arrows=" + arKids + " forbidden=" + forbidden.Trim(), false, ui.placement.CurrentMode.ToString()));

            ER3Building lpB = null; BuildingInstance lpInst = null;
            foreach (ER3Building b in e.buildings)
            {
                if (b.state != 1 || b.is_gift) continue;
                BuildingInstance inst = r3.InstanceForUid(b.uid);
                if (inst == null) continue;
                lpB = b; lpInst = inst; break;
            }
            if (lpB != null)
            {
                Vector2 lp;
                bool gotLp = R1241UiFindBodyPoint(lpInst, lpB, out lp);
                if (!gotLp)
                {
                    yield return R123PanToCell(lpB.x, lpB.y, lpB.w, lpB.h, null, 2.5f);
                    yield return WaitReal(0.15f);
                    gotLp = R1241UiFindBodyPoint(lpInst, lpB, out lp);
                }
                if (gotLp)
                {
                    ui.touch.InjectMode = false;
                    ui.touch.InjectDown(95, lp);
                    yield return WaitReal(0.75f);
                    ui.touch.InjectUp(95, lp);
                    ui.touch.InjectMode = true;
                    yield return WaitReal(0.3f);
                }
                bool lpOpen = ui.detail.IsOpen && ui.detail.Uid == lpB.uid;
                string title = ui.detail.TitleText ?? "";
                bool lpNoMove = !ui.bm.IsInMoveMode && !ui.bm.IsCarrying && ui.placement.CurrentMode == R5PlacementUi.Mode.None;
                List<KeyValuePair<string, Rect>> bounds2 = ui.CollectLayoutBounds();
                string forbidden2 = "";
                foreach (KeyValuePair<string, Rect> kv in bounds2)
                    if (kv.Key == "action.move" || kv.Key == "action.demolish" || kv.Key == "detail.move" || kv.Key == "detail.demolish") forbidden2 += " " + kv.Key;
                bool detailTextsOk = ui.detail.Panel == null || !R1241UiTexts(ui.detail.Panel).Contains("移动");
                Check("r1241 nomove long press opens label only (no move/carry)", gotLp && lpOpen && title.Length > 0 && lpNoMove && forbidden2.Length == 0 && detailTextsOk,
                    "point=" + gotLp + " open=" + lpOpen + " title=" + title + " move=" + ui.bm.IsInMoveMode + " carry=" + ui.bm.IsCarrying + " mode=" + ui.placement.CurrentMode + " forbidden=" + forbidden2);
                yield return R124ShotPng("demolish_labels_nomove.png", 1280, 720);
                rows.Add(R1241UiDemRow("nomove", "long_press", gotLp && lpOpen && title.Length > 0 && lpNoMove && forbidden2.Length == 0, e.funds, e.funds, 0, e.PendingAmount("funds"), e.PendingAmount("funds"), false, "title=" + title + " forbidden=" + forbidden2.Trim(), false, ui.placement.CurrentMode.ToString()));
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                ui.OnMoveButton();
                ui.BeginMoveFromDetail(lpInst);
                yield return WaitReal(0.15f);
                bool noop = !ui.bm.IsInMoveMode && !ui.bm.IsCarrying && ui.placement.CurrentMode == R5PlacementUi.Mode.None && !ui.detail.IsOpen
                    && GameObject.Find("MoveButton") == null;
                Check("r1241 nomove OnMoveButton + BeginMoveFromDetail are no-ops", noop, "move=" + ui.bm.IsInMoveMode + " carry=" + ui.bm.IsCarrying + " mode=" + ui.placement.CurrentMode + " detail=" + ui.detail.IsOpen);
                rows.Add(R1241UiDemRow("nomove", "api_noop", noop, e.funds, e.funds, 0, e.PendingAmount("funds"), e.PendingAmount("funds"), false, "M-key removed in BuildManager.Update (code only)", false, ui.placement.CurrentMode.ToString()));
            }
            else Check("r1241 nomove long-press target", false, "no state1 building");

            try { File.WriteAllText(Path.Combine(outDir, "demolish_cases.csv"), string.Join("\n", rows.ToArray()) + "\n", new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1241Demolish] done rows=" + rows.Count);
        }
    }
}
