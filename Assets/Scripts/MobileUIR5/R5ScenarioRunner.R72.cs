using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Day10R7;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileUIR5
{
    // r7_r72: drives day-9 continue into the R7.2 opening and records phase evidence.
    public partial class R5ScenarioRunner
    {
        private IEnumerator R72Shot(string name)
        {
            yield return null;
            yield return ShotWin(Path.Combine(outDir, name));
        }

        private IEnumerator RunR72()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            string[] args = Environment.GetCommandLineArgs();
            bool shots = ArgOf(args, "-r72shots") != null;
            bool finish = ArgOf(args, "-r72finish") != null;
            float holdAfter = 10f;
            string hs = ArgOf(args, "-r72hold");
            if (hs != null && float.TryParse(hs, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hv)) holdAfter = Mathf.Max(0f, hv);
            float t0 = Time.unscaledTime;
            yield return T7ContinueFromMenu();
            GameManager gm = GameManager.Instance;
            Check("r72 runtime ready", gm != null, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "null");
            for (int g = 0; g < 6 && ui != null && ui.Active && ui.SpeedIndex != 0 && !ui.PausedNow; g++) { ui.CycleSpeed(); yield return null; }
            // Wait for day 9 to end and the R7.2 opening to attach.
            float w0 = Time.unscaledTime;
            R7BattleController c = null;
            bool sawDay9End = false;
            while (Time.unscaledTime - w0 < 180f)
            {
                yield return null;
                if (gm == null) break;
                if (ui != null && ui.Active && ui.dayIntro.Visible && ui.dayIntro.Elapsed > 0.28f) ui.dayIntro.Skip();
                if (gm.day >= 10 || gm.CurrentState == GameState.Finale) sawDay9End = true;
                if ((c = R7BattleController.Instance) != null && c.opening != null) break;
            }
            Check("r72 day9 ended into opening", sawDay9End && c != null && c.opening != null,
                "day=" + (gm != null ? gm.day : -1) + " state=" + (gm != null ? gm.CurrentState.ToString() : "-") + " ctrl=" + (c != null) + " opening=" + (c != null && c.opening != null));
            if (c == null || c.opening == null) { WriteR72Report(null, null); yield break; }

            string lastPhase = "";
            int shotIdx = 0;
            bool sawBlackout = false, sawExplore = false, sawLocked = false, sawPush = false, sawFreeze = false;
            bool sawCuts = false, sawSeal = false, sawPullout = false, sawAllred = false, sawBlack = false, sawStreet = false;
            bool shotStreetBack = false, shotStreetSide = false, shotStreetFront = false, shotStreetWide = false, shotPullMid = false, shotCut = false;
            bool shotStreetIsland2 = false;
            int cutShots = 0;
            float handoverAt = -1f;
            float freezeShot =0f;
            while (c.opening.Active && Time.unscaledTime - t0 < 240f)
            {
                yield return null;
                R7OpeningDirector op = c.opening;
                if (op == null) break;
                string ph = op.Phase;
                if (ph != lastPhase)
                {
                    if (ph == "blackout") sawBlackout = true;
                    if (ph == "explore") { sawExplore = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_town.png"); }
                    if (ph == "locked") { sawLocked = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_locked.png"); }
                    if (ph == "push") { sawPush = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_push.png"); }
                    if (ph == "freeze") { sawFreeze = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_freeze.png"); }
                    if (ph == "cuts") { sawCuts = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_cuts.png"); }
                    if (ph == "seal") { sawSeal = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_seal.png"); }
                    if (ph == "far") { if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_far.png"); }
                    if (ph == "pullout") { sawPullout = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_pullout.png"); }
                    if (ph == "allred") { sawAllred = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_allred.png"); }
                    if (ph == "black") { sawBlack = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_black.png"); }
                    if (ph == "street") { sawStreet = true; if (shots) yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_street_back.png"); }
                    Debug.Log("[R72Scenario] phase " + lastPhase + " -> " + ph + " t=" + op.Clock.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                    lastPhase = ph;
                }
                if (shots && ph == "freeze")
                {
                    float ft = op.FreezeTime;
                    if (freezeShot < 1f && ft >= 8.5f) { freezeShot = 1f; yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_knock1.png"); }
                    else if (freezeShot < 2f && ft >= 10.2f) { freezeShot = 2f; yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_knock2.png"); }
                }
                if (shots && ph == "cuts" && !shotCut)
                {
                    yield return WaitReal(0.55f);
                    shotCut = true;
                    yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_break.png");
                }
                if (shots && ph == "pullout" && !shotPullMid)
                {
                    yield return WaitReal(1.9f);
                    shotPullMid = true;
                    yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_flood.png");
                }
                if (shots && ph == "street")
                {
                    float st = op.StreetTime;
                    if (!shotStreetBack && st >= 0.7f) { shotStreetBack = true; yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_gaze_back.png"); }
                    if (!shotStreetSide && st >= 2.18f && st < 2.6f) { shotStreetSide = true; yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_gaze_turn.png"); }
                    if (!shotStreetFront && st >= 2.9f && st < 3.5f) { shotStreetFront = true; yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_gaze_front.png"); }
                    float[] cutAt = { 3.62f, 4.45f, 5.10f, 5.58f, 5.92f, 6.13f };
                    if (cutShots < 6 && st >= cutAt[cutShots] && st < cutAt[cutShots] + 0.35f)
                    {
                        string cn = "r72_" + (++shotIdx).ToString("00") + "_gaze_cut" + (cutShots + 1) + ".png";
                        cutShots++;
                        yield return R72Shot(cn);
                    }
                    if (!shotStreetWide && st >= 6.55f && st < 7.5f) { shotStreetWide = true; yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_gaze_island.png"); }
                    if (!shotStreetIsland2 && st >= 8.7f && st < 9.15f) { shotStreetIsland2 = true; yield return R72Shot("r72_" + (++shotIdx).ToString("00") + "_gaze_island2.png"); }
                }
            }
            handoverAt = Time.unscaledTime;
            R7OpeningDirector opr = c.opening;
            Dictionary<string, object> opRep = opr != null ? opr.Report() : null;
            Check("r72 opening handover", c.opening != null && !c.opening.Active,
                "active=" + (c.opening != null && c.opening.Active) + " phase=" + (c.opening != null ? c.opening.Phase : "null") + " real=" + Math.Round(Time.unscaledTime - t0, 1));
            Check("r72 phase chain", sawBlackout && sawExplore && sawFreeze && sawPullout && sawAllred && sawBlack && sawStreet,
                "blackout=" + sawBlackout + " explore=" + sawExplore + " locked=" + sawLocked + " push=" + sawPush + " freeze=" + sawFreeze
                + " cuts=" + sawCuts + " seal=" + sawSeal + " pullout=" + sawPullout + " allred=" + sawAllred + " black=" + sawBlack + " street=" + sawStreet);
            Check("r72 hud restored", c.hud != null && !c.hud.OpeningLayoutActive && c.hud.Visible, "openingLayout=" + (c.hud != null && c.hud.OpeningLayoutActive));
            double simAtHandover = c.sim != null ? c.sim.now : 0;
            yield return WaitReal(holdAfter);
            double simAfter = c.sim != null ? c.sim.now : 0;
            Check("r72 battle runs after handover", simAfter > simAtHandover + holdAfter * 0.5,
                "simHandover=" + Math.Round(simAtHandover, 2) + " simAfter=" + Math.Round(simAfter, 2) + " real=" + holdAfter);
            int resViews = c.world != null ? c.world.ActiveResidentViews : 0;
            Check("r72 residents alive at +10s", resViews > 0, "views=" + resViews);
            if (R7Day10Flow.KiraAllowed)
            {
                Check("r72 heart branch kira allowed", true, "kiraCasts=" + (c.sim != null ? c.sim.kiraCasts : -1));
            }
            else
            {
                Check("r72 no-heart kira zero casts", c.sim == null || (c.sim.kiraCasts == 0 && c.sim.kiraRescued == 0),
                    "casts=" + (c.sim != null ? c.sim.kiraCasts : -1) + " rescued=" + (c.sim != null ? c.sim.kiraRescued : -1));
            }
            if (shots) yield return R72Shot("r72_battle_plus.png");

            bool endingKiraShown = false;
            string endingTitle = "", endingKiraLine = "";
            if (finish && c.sim != null)
            {
                c.SetSpeed(4f);
                while (!c.finished && Time.unscaledTime - handoverAt < 260f)
                {
                    yield return null;
                    if (c.sim != null && c.sim.ended && !c.finished) break;
                }
                // keep speed at 4x in case UI reset it
                c.SetSpeed(4f);
                float fw = Time.unscaledTime;
                while (!c.finished && Time.unscaledTime - fw < 230f) { c.SetSpeed(4f); yield return null; }
                Check("r72 battle finished", c.finished && c.summary != null, "finished=" + c.finished + " sim=" + (c.sim != null ? Math.Round(c.sim.now, 1) : -1));
                if (c.finished)
                {
                    var ev = new R7EndingView();
                    yield return R7WaitEnding(c, ev);
                    endingTitle = ev.title ?? "";
                    yield return WaitReal(1.6f);
                    FinalePresentation pres = FindObjectOfType<FinalePresentation>();
                    if (pres != null)
                    {
                        FieldInfo fk = typeof(FinalePresentation).GetField("endingKira", F9Inst);
                        FieldInfo fl = typeof(FinalePresentation).GetField("endingKiraLine", F9Inst);
                        FieldInfo fn = typeof(FinalePresentation).GetField("endingKiraName", F9Inst);
                        var img = fk != null ? fk.GetValue(pres) as UnityEngine.UI.Image : null;
                        var line = fl != null ? fl.GetValue(pres) as TMPro.TextMeshProUGUI : null;
                        var nm = fn != null ? fn.GetValue(pres) as TMPro.TextMeshProUGUI : null;
                        endingKiraShown = img != null && img.gameObject.activeSelf && img.sprite != null && img.color.a > 0.02f;
                        endingKiraLine = (line != null && line.gameObject.activeSelf && line.alpha > 0.02f ? line.text : "") + (nm != null && nm.gameObject.activeSelf ? "|" + nm.text : "");
                    }
                    if (!R7Day10Flow.KiraAllowed)
                    {
                        Check("r72 no-heart ending kira absent", !endingKiraShown && string.IsNullOrEmpty(endingKiraLine), "img=" + endingKiraShown + " line=" + endingKiraLine);
                        Check("r72 battle kira stats zero", c.sim.kiraCasts == 0 && c.sim.kiraRescued == 0, "casts=" + c.sim.kiraCasts + " rescued=" + c.sim.kiraRescued);
                    }
                    Check("r72 ending shown", !string.IsNullOrEmpty(endingTitle), "title=" + endingTitle);
                    if (shots) yield return R72Shot("r72_ending.png");
                }
            }
            WriteR72Report(opRep, new Dictionary<string, object>
            {
                ["kiraAllowed"] = R7Day10Flow.KiraAllowed,
                ["simAtHandover"] = Math.Round(simAtHandover, 2),
                ["simAfterHold"] = Math.Round(simAfter, 2),
                ["resViews"] = resViews,
                ["sawLocked"] = sawLocked, ["sawPush"] = sawPush, ["sawCuts"] = sawCuts, ["sawSeal"] = sawSeal,
                ["endingTitle"] = endingTitle, ["endingKiraShown"] = endingKiraShown, ["endingKiraLine"] = endingKiraLine,
                ["kiraCasts"] = c.sim != null ? c.sim.kiraCasts : -1,
                ["kiraRescued"] = c.sim != null ? c.sim.kiraRescued : -1,
                ["elapsed"] = Math.Round(Time.unscaledTime - t0, 1),
            });
            yield return WaitReal(0.3f);
        }

        private void WriteR72Report(Dictionary<string, object> openingRep, Dictionary<string, object> extra)
        {
            var rep = new Dictionary<string, object>
            {
                ["scenario"] = "r7_r72",
                ["opening"] = openingRep,
                ["extra"] = extra,
                ["checks"] = new List<string>(checks),
            };
            try
            {
                Directory.CreateDirectory(outDir);
                File.WriteAllText(Path.Combine(outDir, "r72_report.json"), ER3Json.Write(rep, true), new UTF8Encoding(false));
            }
            catch (Exception ex) { Debug.LogError("[R72Scenario] report write failed: " + ex.Message); }
        }
    }
}
