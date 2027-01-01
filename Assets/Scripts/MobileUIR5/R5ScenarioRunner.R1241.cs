using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.4.1 acceptance: menu transition (#2), skip prologue (#4), world shadows (#23).
    public partial class R5ScenarioRunner
    {
        private static bool R1241Alive(object o)
        {
            UnityEngine.Object u = o as UnityEngine.Object;
            return u != null;
        }

        private static object R1241Invoke(object o, string name, params object[] args)
        {
            if (o == null) return null;
            try
            {
                MethodInfo mi = o.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return mi != null ? mi.Invoke(o, args) : null;
            }
            catch (Exception e) { return e; }
        }

        private static int R1241Count(string s, string needle)
        {
            if (string.IsNullOrEmpty(s) || string.IsNullOrEmpty(needle)) return 0;
            int n = 0, i = 0;
            while ((i = s.IndexOf(needle, i, StringComparison.Ordinal)) >= 0) { n++; i += needle.Length; }
            return n;
        }

        private static float R1241PropF(object o, string member, float def = 0f)
        {
            if (o == null) return def;
            object v = F9Prop(o, member);
            if (v is float f) return f;
            if (v is double d) return (float)d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1f : 0f;
            return def;
        }

        private static bool R1241PropB(object o, string member)
        {
            if (o == null) return false;
            object v = F9Prop(o, member);
            return v is bool b && b;
        }

        private string R1241SpriteName(string objName)
        {
            GameObject go = GameObject.Find(objName);
            if (go == null) return "none";
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            return sr != null && sr.sprite != null ? sr.sprite.name : "nosprite";
        }

        private void R1241HostVeil(out bool active, out float progress)
        {
            active = false; progress = 0f;
            object host = F9FindComp("PrologueHost");
            if (host == null) return;
            RawImage veil = R1236Field(host, "veil") as RawImage;
            if (veil == null || !veil.gameObject.activeInHierarchy) return;
            active = true;
            Material m = veil.material;
            progress = m != null && m.HasProperty("_Progress") ? m.GetFloat("_Progress") : 1f;
        }

        private IEnumerator R1241ClickNew(object ctrl, string label)
        {
            object b1 = F9CallRet(ctrl, "ButtonRef", 1);
            Button nb = b1 != null ? F9Prop(b1, "Button") as Button : null;
            bool clicked = nb != null && F9ClickButton(nb, label);
            if (!clicked) F9Call(ctrl, "ClickButton", 1);
            yield return WaitReal(0.2f);
            if (SceneManager.GetActiveScene().name == "MainMenu_Waterline" && R1241Alive(ctrl) && F9BoolProp(ctrl, "PanelOpen"))
                F9Call(ctrl, "ConfirmNewGame");
        }

        // ======================= #2 菜单转场 =======================

        private IEnumerator RunR1241Transition()
        {
            Application.runInBackground = true;
            string mode = R1236Arg("-r1241mode") ?? "new";
            f9Report.Clear(); f9Shots.Clear();
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1241 transition menu ready", ctrl != null, SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            yield return WaitReal(2.2f);
            if (cam == null) cam = Camera.main;
            object tr = F9Prop(ctrl, "Transition");
            Check("r1241 transition component exists", tr != null);
            if (tr == null) yield break;
            string wantTarget = mode == "continue" ? "SampleScene" : (PrologueSwitch.Enabled ? "Prologue" : "SampleScene");
            bool contVisible = R1241PropB(ctrl, "ContinueVisible");
            Check("r1241 transition mode=" + mode + " menu entry state", mode != "continue" || contVisible, "continueVisible=" + contVisible + " target=" + wantTarget);

            string framesDir = Path.Combine(outDir, "frames_transition_" + mode);
            R123FrameRecorder.Begin(framesDir, 30, 82, 14f);
            yield return WaitReal(0.35f);
            R123FrameRecorder.Mark("menu_idle");
            yield return ShotWin("menu_before_" + mode + ".png");
            var inv = CultureInfo.InvariantCulture;
            var rows = new List<string> { "frame,time,scene,active,loading,committed,failed,distort,cover,curtain,sample_ready,prologue_ready,target" };
            float t0 = Time.unscaledTime;
            bool clicked = false;
            if (mode == "continue") clicked = BClickContinue(ctrl, "r1241-continue");
            else
            {
                object b1 = F9CallRet(ctrl, "ButtonRef", 1);
                Button nb = b1 != null ? F9Prop(b1, "Button") as Button : null;
                clicked = nb != null && F9ClickButton(nb, "r1241-newgame");
                if (!clicked) F9Call(ctrl, "ClickButton", 1);
                if (R1241Alive(ctrl) && F9BoolProp(ctrl, "PanelOpen")) { F9Call(ctrl, "ConfirmNewGame"); clicked = true; }
            }
            R123FrameRecorder.Mark("clicked");
            Check("r1241 transition mode=" + mode + " entry clicked", clicked);

            bool doubleTried = false;
            bool sawActive = false, sawLoading = false, sawCommit = false, sawDistortShot = false, sawRevealShot = false, sawFadeShot = false;
            float maxDistort = 0f;
            bool badSceneBeforeBlack = false, badReveal = false, badIsland = false, badAfter = false;
            bool coveredAtSwitch = false;
            int targetStartFrame = -1, readyFrame = -1, firstRevealFrame = -1;
            string revealIsland = "";
            string timeline = "";
            float endAt = -1f;
            string prevScene = SceneManager.GetActiveScene().name;
            while (Time.unscaledTime - t0 < 25f)
            {
                string scene = SceneManager.GetActiveScene().name;
                bool alive = R1241Alive(ctrl);
                bool active = alive && R1241PropB(tr, "Active");
                bool loading = alive && R1241PropB(tr, "LoadingStarted");
                bool committed = alive && R1241PropB(tr, "Committed");
                bool failed = alive && R1241PropB(tr, "Failed");
                float distort = alive ? R1241PropF(tr, "DistortStrength") : 0f;
                float cover = alive ? R1241PropF(tr, "CoverAlpha") : 0f;
                string target = alive ? (F9Prop(tr, "TargetScene") as string ?? "") : wantTarget;
                float curtain = R1241Curtain.Alpha;
                bool sampleReady = R1241Readiness.SampleSceneReady;
                bool prologueReady = R1241Readiness.PrologueReady;
                if (active) sawActive = true;
                if (loading) sawLoading = true;
                if (distort > maxDistort) maxDistort = distort;
                if (committed && !sawCommit)
                {
                    sawCommit = true;
                    timeline = F9CallRet(ctrl, "DumpEnterTimeline") as string ?? "";
                }
                rows.Add(Time.frameCount + "," + (Time.unscaledTime - t0).ToString("0.000", inv) + "," + scene + ","
                    + (active ? 1 : 0) + "," + (loading ? 1 : 0) + "," + (committed ? 1 : 0) + "," + (failed ? 1 : 0) + ","
                    + distort.ToString("0.000", inv) + "," + cover.ToString("0.000", inv) + "," + curtain.ToString("0.000", inv) + ","
                    + (sampleReady ? 1 : 0) + "," + (prologueReady ? 1 : 0) + "," + target);
                if (!doubleTried && active && alive)
                {
                    doubleTried = true;
                    if (mode != "continue") { F9Call(ctrl, "ClickButton", 1); R1241Invoke(ctrl, "OnNewGame"); }
                    else R1241Invoke(ctrl, "OnContinue");
                }
                if (scene == "MainMenu_Waterline" && alive && active && !sawDistortShot && distort > 0.35f && cover < 0.85f)
                {
                    sawDistortShot = true;
                    R123FrameRecorder.Mark("distort_mid");
                }
                if (scene != prevScene)
                {
                    if (!(sawCommit && curtain >= 0.999f)) badSceneBeforeBlack = true;
                    prevScene = scene;
                }
                if (scene == wantTarget)
                {
                    if (targetStartFrame < 0)
                    {
                        targetStartFrame = Time.frameCount;
                        coveredAtSwitch = curtain >= 0.999f;
                        R123FrameRecorder.Mark("scene_switch");
                    }
                    bool ready = wantTarget == "SampleScene" ? sampleReady : prologueReady;
                    if (!ready && curtain < 0.999f) badReveal = true;
                    if (ready && readyFrame < 0) { readyFrame = Time.frameCount; R123FrameRecorder.Mark("target_ready"); }
                    if (firstRevealFrame < 0 && curtain < 0.999f)
                    {
                        firstRevealFrame = Time.frameCount;
                        revealIsland = R1241SpriteName("island_draw_1");
                        if (wantTarget == "SampleScene") badIsland = !(R1241Readiness.IslandApplied && revealIsland.Contains("island_r52_plate"));
                        R123FrameRecorder.Mark("reveal");
                    }
                    if (!sawRevealShot && curtain <= 0.55f)
                    {
                        sawRevealShot = true;
                        R123FrameRecorder.Mark("reveal_half");
                    }
                    if (firstRevealFrame >= 0 && curtain <= 0.001f)
                    {
                        if (endAt < 0f) endAt = Time.unscaledTime;
                        if (Time.unscaledTime - endAt > 0.35f) break;
                    }
                }
                else if (sawCommit && scene != "MainMenu_Waterline" && scene != wantTarget) badAfter = true;
                yield return null;
            }
            if (R1241Alive(ctrl))
            {
                string tl2 = F9CallRet(ctrl, "DumpEnterTimeline") as string;
                if (!string.IsNullOrEmpty(tl2)) timeline = tl2;
            }
            R123FrameRecorder.Mark("done");
            yield return WaitReal(0.25f);
            R123FrameRecorder.Stop();
            yield return WaitReal(0.25f);
            try { File.WriteAllText(Path.Combine(outDir, "transition_frames_" + mode + ".csv"), string.Join("\n", rows.ToArray()) + "\n", new UTF8Encoding(false)); } catch { }
            try { File.WriteAllText(Path.Combine(outDir, "transition_timeline_" + mode + ".txt"), timeline ?? "", new UTF8Encoding(false)); } catch { }
            int begins = R1241Count(timeline, "begin kind=");
            int commits = R1241Count(timeline, "commit kind=");
            bool blackFull = timeline.Contains("black-full");
            Check("r1241 transition mode=" + mode + " distort ramp", maxDistort > 1.0f && sawActive, "maxDistort=" + maxDistort.ToString("0.000", inv) + " active=" + sawActive);
            Check("r1241 transition mode=" + mode + " loading target", sawLoading && timeline.Contains("load-start target=" + wantTarget), "loading=" + sawLoading + " target=" + wantTarget);
            Check("r1241 transition mode=" + mode + " black full before switch", blackFull && coveredAtSwitch && !badSceneBeforeBlack, "blackFull=" + blackFull + " coveredAtSwitch=" + coveredAtSwitch + " badTransition=" + badSceneBeforeBlack);
            Check("r1241 transition mode=" + mode + " single commit double-click safe", begins == 1 && commits == 1 && sawCommit, "begins=" + begins + " commits=" + commits);
            Check("r1241 transition mode=" + mode + " reaches target", targetStartFrame >= 0 && readyFrame >= 0, "target=" + wantTarget + " start=" + targetStartFrame + " ready=" + readyFrame);
            Check("r1241 transition mode=" + mode + " no premature reveal", !badReveal && firstRevealFrame >= 0, "badReveal=" + badReveal + " revealFrame=" + firstRevealFrame);
            Check("r1241 transition mode=" + mode + " island applied before reveal", !badIsland && (wantTarget != "SampleScene" || revealIsland.Contains("island_r52_plate")), "island=" + revealIsland + " applied=" + R1241Readiness.IslandApplied);
            Check("r1241 transition mode=" + mode + " no blank scene or menu return", !badAfter, "badAfter=" + badAfter);
            yield return ShotWin("transition_after_" + mode + ".png");
            Debug.Log("[R1241Transition] mode=" + mode + " target=" + wantTarget + " maxDistort=" + maxDistort.ToString("0.00", inv) + " revealIsland=" + revealIsland);
        }

        // ======================= #4 跳过序章 =======================

        private IEnumerator R1241DrivePrologueToAwake(object dir)
        {
            yield return F9Wait(() => F9Line(dir) == "call", 12f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "call2", 6f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "awake" && F9Fully(dir), 12f);
        }

        private IEnumerator R1241DrivePrologueToMid(object dir)
        {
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
        }

        private IEnumerator R1241DrivePrologueNatural(object dir)
        {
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
        }

        private IEnumerator RunR1241Skip()
        {
            Application.runInBackground = true;
            string mode = R1236Arg("-r1241skipmode") ?? "cold";
            f9Report.Clear(); f9Shots.Clear();
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1241 skip menu ready", ctrl != null, SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            yield return WaitReal(1.4f);
            if (cam == null) cam = Camera.main;
            yield return R1241ClickNew(ctrl, "r1241-skip-new");
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "Prologue" && F9PrologueDir() != null, 30f);
            object dir = F9PrologueDir();
            Check("r1241 skip mode=" + mode + " reaches prologue", SceneManager.GetActiveScene().name == "Prologue" && dir != null, SceneManager.GetActiveScene().name);
            if (dir == null) yield break;
            yield return F9Wait(() => R1241Readiness.PrologueReady && R1241Curtain.Alpha <= 0.02f, 10f);
            yield return WaitReal(0.15f);
            if (mode == "mid")
            {
                yield return R1241DrivePrologueToMid(dir);
                yield return WaitReal(0.25f);
            }
            else if (mode == "natural")
            {
                yield return R1241DrivePrologueNatural(dir);
            }
            string framesDir = Path.Combine(outDir, "frames_skip_" + mode);
            R123FrameRecorder.Begin(framesDir, 30, 82, 30f);
            R123FrameRecorder.Mark("monitor_start");
            var inv = CultureInfo.InvariantCulture;
            var rows = new List<string> { "frame,time,scene,prologue_ready,sample_ready,island_sprite,island_applied,curtain,veil_active,veil_progress,cloud_active,cloud_progress,handoff,reveal,title,obj,dialogue" };
            float t0 = Time.unscaledTime;
            bool skipSent = mode == "natural";
            int triggerFrame = -1;
            int badUncovered = 0, badOldIsland = 0, badBlankScene = 0, firstSampleFrame = -1, firstRevealFrame = -1;
            bool sawTutorial = false, sawSampleReady = false, sawCoveredShot = false, sawRevealShot = false;
            string endObj = "";
            float tutorialAt = -1f;
            float deadline = mode == "cold" ? 18f : 22f;
            string skipCg = "";
            while (Time.unscaledTime - t0 < deadline)
            {
                string scene = SceneManager.GetActiveScene().name;
                bool aliveDir = R1241Alive(dir);
                if (!skipSent && aliveDir)
                {
                    bool can = R1241Invoke(dir, "CanSkip") is bool cb && cb;
                    if (can && (mode == "cold" || Time.frameCount > 2))
                    {
                        skipCg = F9Cg(dir) + ":" + F9Line(dir);
                        R1241Invoke(dir, "RequestSkip", "scenario-" + mode);
                        skipSent = true;
                        triggerFrame = Time.frameCount;
                        R123FrameRecorder.Mark("skip_request");
                    }
                }
                bool veilActive; float veilProgress;
                R1241HostVeil(out veilActive, out veilProgress);
                float cloudProgress = 0f; bool cloudActive = false;
                if (aliveDir)
                {
                    Material cm = R1236Field(dir, "cloudMat") as Material;
                    if (cm != null && cm.HasProperty("_Progress")) cloudProgress = cm.GetFloat("_Progress");
                    object ca = R1236Field(dir, "cloudCoverActive");
                    cloudActive = ca is bool cab && cab;
                }
                object handoff = F9Handoff();
                bool hasHandoff = handoff != null;
                float reveal = hasHandoff ? R1241PropF(handoff, "RevealProgress", 1f) : 0f;
                float title = hasHandoff ? R1241PropF(handoff, "TitleAlpha") : 0f;
                string obj = hasHandoff ? (F9Prop(handoff, "ObjectiveText") as string ?? "") : "";
                bool dialogue = hasHandoff && R1241PropB(handoff, "DialogueVisible");
                string islandSprite = R1241SpriteName("island_draw_1");
                bool sampleReady = R1241Readiness.SampleSceneReady;
                bool prologueReady = R1241Readiness.PrologueReady;
                bool islandApplied = R1241Readiness.IslandApplied;
                float curtain = R1241Curtain.Alpha;
                rows.Add(Time.frameCount + "," + (Time.unscaledTime - t0).ToString("0.000", inv) + "," + scene + ","
                    + (prologueReady ? 1 : 0) + "," + (sampleReady ? 1 : 0) + "," + islandSprite + "," + (islandApplied ? 1 : 0) + ","
                    + curtain.ToString("0.000", inv) + "," + (veilActive ? 1 : 0) + "," + veilProgress.ToString("0.000", inv) + ","
                    + (cloudActive ? 1 : 0) + "," + cloudProgress.ToString("0.000", inv) + "," + (hasHandoff ? 1 : 0) + ","
                    + reveal.ToString("0.000", inv) + "," + title.ToString("0.000", inv) + "," + CsvField(obj) + "," + (dialogue ? 1 : 0));
                if (scene == "SampleScene")
                {
                    if (firstSampleFrame < 0)
                    {
                        firstSampleFrame = Time.frameCount;
                        R123FrameRecorder.Mark("sample_scene");
                    }
                    if (sampleReady) sawSampleReady = true;
                    bool covered = curtain >= 0.999f || (veilActive && veilProgress >= 0.999f) || cloudProgress >= 0.999f;
                    if (!sampleReady)
                    {
                        if (!covered) badUncovered++;
                        if (covered && !sawCoveredShot && firstSampleFrame > 0)
                        {
                            sawCoveredShot = true;
                            R123FrameRecorder.Mark("sample_covered");
                        }
                    }
                    else
                    {
                        if (!islandApplied || !islandSprite.Contains("island_r52_plate")) badOldIsland++;
                        if (firstRevealFrame < 0) firstRevealFrame = Time.frameCount;
                        if (!sawRevealShot && veilProgress < 0.5f)
                        {
                            sawRevealShot = true;
                            R123FrameRecorder.Mark("sample_reveal");
                        }
                    }
                }
                else if (scene == "" || scene == "Untitled")
                {
                    badBlankScene++;
                }
                if (hasHandoff && F9HStarted(handoff) && !sawTutorial)
                {
                    sawTutorial = true;
                    tutorialAt = Time.unscaledTime;
                    R123FrameRecorder.Mark("tutorial_start");
                }
                if (hasHandoff) endObj = obj;
                if (sawTutorial && sawSampleReady && Time.unscaledTime - tutorialAt > 0.6f) break;
                yield return null;
            }
            R123FrameRecorder.Mark("done");
            yield return WaitReal(0.2f);
            R123FrameRecorder.Stop();
            yield return WaitReal(0.2f);
            try { File.WriteAllText(Path.Combine(outDir, "skip_frames_" + mode + ".csv"), string.Join("\n", rows.ToArray()) + "\n", new UTF8Encoding(false)); } catch { }
            Check("r1241 skip mode=" + mode + " skip requested", skipSent || mode == "natural", "triggerFrame=" + triggerFrame + " at=" + skipCg);
            if (mode == "mid")
                Check("r1241 skip mid triggered at mid prologue CG3", skipCg.StartsWith("3:"), "at=" + skipCg + " triggerFrame=" + triggerFrame);
            Check("r1241 skip mode=" + mode + " reaches SampleScene", firstSampleFrame >= 0 && sawSampleReady, "first=" + firstSampleFrame + " ready=" + sawSampleReady);
            Check("r1241 skip mode=" + mode + " no uncovered frame before ready", badUncovered == 0, "badUncovered=" + badUncovered);
            Check("r1241 skip mode=" + mode + " no old island or blank flash", badOldIsland == 0 && badBlankScene == 0, "badOldIsland=" + badOldIsland + " badBlank=" + badBlankScene);
            Check("r1241 skip mode=" + mode + " tutorial starts", sawTutorial && sawSampleReady && firstRevealFrame >= 0, "tutorial=" + sawTutorial + " reveal=" + firstRevealFrame);
            yield return WaitReal(0.5f);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            object handoff2 = F9Handoff();
            string objNow = handoff2 != null ? (F9Prop(handoff2, "ObjectiveText") as string ?? "") : "";
            string objSafe = objNow.Replace("\r", " ").Replace("\n", " ");
            int step0 = handoff2 != null ? F9HStep(handoff2) : -1;
            Vector2 bc;
            bool clickedBuild = BoundsCenter("action.build", out bc) && ClickSafe("r1241-skip-build", bc);
            float tw = Time.unscaledTime;
            while (Time.unscaledTime - tw < 4f)
            {
                object h3 = F9Handoff();
                R5MobileUI r5 = R5MobileUI.Instance;
                if ((h3 != null && F9HStep(h3) > step0) || (r5 != null && r5.catalog != null && r5.catalog.IsOpen)) break;
                yield return null;
            }
            object h4 = F9Handoff();
            bool inputOk = clickedBuild && ((h4 != null && F9HStep(h4) > step0) || (R5MobileUI.Instance != null && R5MobileUI.Instance.catalog.IsOpen));
            Check("r1241 skip mode=" + mode + " tutorial objective and input alive", inputOk && !string.IsNullOrEmpty(objNow), "obj=" + objSafe + " endObj=" + endObj.Replace("\n", " ") + " step=" + step0 + "->" + (h4 != null ? F9HStep(h4) : -1) + " clicked=" + clickedBuild);
            yield return ShotWin("skip_tutorial_" + mode + ".png");
            Debug.Log("[R1241Skip] mode=" + mode + " rows=" + rows.Count + " trigger=" + triggerFrame + " firstSample=" + firstSampleFrame + " reveal=" + firstRevealFrame);
        }

        // ======================= #23 世界阴影 =======================

        private static Texture2D R1241LoadPng(string path)
        {
            if (!File.Exists(path)) return null;
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!t.LoadImage(File.ReadAllBytes(path))) { UnityEngine.Object.Destroy(t); return null; }
            return t;
        }

        private Rect R1241UiRectInRt(RectTransform rt, int w, int h, Camera ucam)
        {
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 vp = ucam.WorldToViewportPoint(c[i]);
                float px = vp.x * w, py = vp.y * h;
                if (px < x0) x0 = px;
                if (px > x1) x1 = px;
                if (py < y0) y0 = py;
                if (py > y1) y1 = py;
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        private float[] R1241RegionDiff(Color32[] a, Color32[] b, int w, int h, Rect r)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(r.xMin), 0, w - 1), x1 = Mathf.Clamp(Mathf.CeilToInt(r.xMax), x0 + 1, w);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(r.yMin), 0, h - 1), y1 = Mathf.Clamp(Mathf.CeilToInt(r.yMax), y0 + 1, h);
            double sum = 0; int max = 0, n = 0;
            for (int y = y0; y < y1; y++)
            {
                int row = y * w;
                for (int x = x0; x < x1; x++)
                {
                    Color32 p = a[row + x], q = b[row + x];
                    int d = (Math.Abs(p.r - q.r) + Math.Abs(p.g - q.g) + Math.Abs(p.b - q.b)) / 3;
                    sum += d; if (d > max) max = d; n++;
                }
            }
            return new[] { n > 0 ? (float)(sum / n) : 0f, max };
        }

        private IEnumerator RunR1241Shadows()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear();
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            ui = R5MobileUI.Instance;
            Check("r1241 shadows ui active", ui != null && cam != null && ui.CameraCtrl != null, "");
            if (ui == null || cam == null || ui.CameraCtrl == null) yield break;
            yield return PrepareDay(9);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            yield return R1237SkipIntro(ui);
            yield return R123SetSpeed(0);
            yield return WaitReal(0.3f);
            CameraController cc = ui.CameraCtrl;
            ui.touch.InjectMode = true;
            CloudShadows cs = FindObjectOfType<CloudShadows>();
            Check("r1241 shadows cloud component world anchored", cs != null && cs.LayerCount >= 2 && cs.IsWorldAnchored, cs != null ? "layers=" + cs.LayerCount + " world=" + cs.IsWorldAnchored : "null");
            if (cs == null) yield break;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (r3 != null && e != null)
            {
                e.funds = 9999; e.stock = 100; r3.SyncHud();
                roadRects.Clear();
                BuildingData roadData = r3.DataFor("road", false);
                int rx = -1, ry = -1;
                for (int y = 44; y <= 68 && rx < 0; y++)
                    for (int x = 20; x <= 42; x++)
                    {
                        if (roadData == null || x + roadData.width > e.w || y + roadData.height > e.h) continue;
                        if (!F9RectTouchesPlaza(x, y, roadData.width, roadData.height)) continue;
                        if (!r3.CanPlaceBuilding(roadData, x, y)) continue;
                        rx = x; ry = y; break;
                    }
                if (rx >= 0) TrySpawn("road", rx, ry);
                e.EnsureComputed();
                ExtendRoads(3);
                e.EnsureComputed();
                int hutUid = BPlaceAdj(r3, e, BAccessibleRoads(e), "harbor_hut", true);
                int treeUid = BPlaceAdj(r3, e, BAccessibleRoads(e), "r58_tree_round_2x2", true);
                if (treeUid < 0) treeUid = BPlaceAdj(r3, e, BAccessibleRoads(e), "big_tree", true);
                r3.SyncAllVisuals();
                e.EnsureComputed();
                yield return WaitReal(0.4f);
                yield return WaitFrames(2);
                BuildingInstance hi = hutUid > 0 ? r3.InstanceForUid(hutUid) : null;
                if (hi != null)
                {
                    Vector2 camNow = ui.CameraCtrl.ExternalPosition;
                    ui.CameraCtrl.ExternalPanByWorld(new Vector3(hi.transform.position.x + 0.4f - camNow.x, hi.transform.position.y + 0.35f - camNow.y, 0f));
                    yield return WaitFrames(3);
                }
                Debug.Log("[R1241Shadows] placed road=" + rx + "," + ry + " hut=" + hutUid + " tree=" + treeUid + " hi=" + (hi != null));
            }
            int inv = 0;
            var invC = CultureInfo.InvariantCulture;
            var rows = new List<string> { "case,cam_x,cam_y,ortho,layer,world_x,world_y,world_w,world_h,scr_layer_x,scr_layer_y,scr_land_x,scr_land_y,off_x,off_y" };
            GameManager gm = GameManager.Instance;
            Vector3 landWorld = new Vector3(2.92f, 0.69f, 0f);
            if (e != null && e.fountain != null && r3.InstanceForUid(e.fountain.uid) != null)
                landWorld = r3.InstanceForUid(e.fountain.uid).transform.position;
            for (int i = 0; i < cs.LayerCount; i++)
            {
                Vector3 wp = cs.LayerWorldPos(i); Vector2 off = cs.LayerOffset(i); Vector3 ws = cs.LayerWorldSize(i);
                Vector3 sl = cam.WorldToScreenPoint(wp); Vector3 sd = cam.WorldToScreenPoint(landWorld);
                rows.Add("start," + cc.ExternalPosition.x.ToString("0.000", invC) + "," + cc.ExternalPosition.y.ToString("0.000", invC) + "," + cc.ExternalOrthoSize.ToString("0.000", invC) + ","
                    + i + "," + wp.x.ToString("0.000", invC) + "," + wp.y.ToString("0.000", invC) + "," + ws.x.ToString("0.000", invC) + "," + ws.y.ToString("0.000", invC) + ","
                    + sl.x.ToString("0.00", invC) + "," + sl.y.ToString("0.00", invC) + "," + sd.x.ToString("0.00", invC) + "," + sd.y.ToString("0.00", invC) + ","
                    + off.x.ToString("0.00000", invC) + "," + off.y.ToString("0.00000", invC));
            }
            yield return R124ShotPng("shadow_center.png", 1280, 720);
            Vector3 w0 = cs.LayerWorldPos(0); Vector3 landW0 = landWorld;
            Vector3 sl0 = cam.WorldToScreenPoint(w0); Vector3 sd0 = cam.WorldToScreenPoint(landW0);
            Vector2 camA = cc.ExternalPosition; float orthoA = cc.ExternalOrthoSize;

            // pan camera: world shadow stays anchored, screen delta matches landmark
            cc.ExternalPanByWorld(new Vector3(2.2f, -1.2f, 0f));
            yield return WaitFrames(3);
            Vector3 w1 = cs.LayerWorldPos(0);
            Vector3 sl1 = cam.WorldToScreenPoint(w1); Vector3 sd1 = cam.WorldToScreenPoint(landW0);
            Vector2 camB = cc.ExternalPosition; float orthoB = cc.ExternalOrthoSize;
            Vector2 dLayer = new Vector2(sl1.x - sl0.x, sl1.y - sl0.y);
            Vector2 dLand = new Vector2(sd1.x - sd0.x, sd1.y - sd0.y);
            float panErr = Vector2.Distance(dLayer, dLand);
            rows.Add("pan," + camB.x.ToString("0.000", invC) + "," + camB.y.ToString("0.000", invC) + "," + orthoB.ToString("0.000", invC) + ",0,"
                + w1.x.ToString("0.000", invC) + "," + w1.y.ToString("0.000", invC) + ",0,0,"
                + sl1.x.ToString("0.00", invC) + "," + sl1.y.ToString("0.00", invC) + "," + sd1.x.ToString("0.00", invC) + "," + sd1.y.ToString("0.00", invC) + ",0,0");
            yield return R124ShotPng("shadow_pan.png", 1280, 720);
            Check("r1241 shadows world layer fixed on pan", Vector3.Distance(w0, w1) < 1e-3f && Vector2.Distance(camA, camB) > 0.05f,
                "worldΔ=" + Vector3.Distance(w0, w1).ToString("0.0000", invC) + " camΔ=" + Vector2.Distance(camA, camB).ToString("0.00", invC));
            Check("r1241 shadows screen delta matches landmark on pan", panErr < 1.0f, "layerDelta=" + dLayer + " landDelta=" + dLand + " err=" + panErr.ToString("0.000", invC));

            // zoom in: screen distance between shadow layer and landmark scales with ortho ratio
            float distBefore = Vector2.Distance(new Vector2(sl1.x, sl1.y), new Vector2(sd1.x, sd1.y));
            float targetZoom = Mathf.Clamp(orthoB * 0.72f, cc.MinZoomSize, cc.MaxZoomSize);
            cc.ExternalZoom(targetZoom, null);
            yield return WaitFrames(3);
            float orthoZ = cc.ExternalOrthoSize;
            Vector3 wZ = cs.LayerWorldPos(0);
            Vector3 slZ = cam.WorldToScreenPoint(wZ); Vector3 sdZ = cam.WorldToScreenPoint(landW0);
            float distAfter = Vector2.Distance(new Vector2(slZ.x, slZ.y), new Vector2(sdZ.x, sdZ.y));
            float wantRatio = orthoB / Mathf.Max(0.01f, orthoZ);
            float gotRatio = distBefore > 0.01f ? distAfter / distBefore : wantRatio;
            rows.Add("zoomin," + cc.ExternalPosition.x.ToString("0.000", invC) + "," + cc.ExternalPosition.y.ToString("0.000", invC) + "," + orthoZ.ToString("0.000", invC) + ",0,"
                + wZ.x.ToString("0.000", invC) + "," + wZ.y.ToString("0.000", invC) + ",0,0,"
                + slZ.x.ToString("0.00", invC) + "," + slZ.y.ToString("0.00", invC) + "," + sdZ.x.ToString("0.00", invC) + "," + sdZ.y.ToString("0.00", invC) + ",0,0");
            yield return R124ShotPng("shadow_zoom_in.png", 1280, 720);
            Check("r1241 shadows zoom world anchored", Vector3.Distance(w1, wZ) < 1e-3f && Mathf.Abs(gotRatio - wantRatio) / wantRatio < 0.03f && orthoZ < orthoB - 0.05f,
                "ratio=" + gotRatio.ToString("0.000", invC) + " want=" + wantRatio.ToString("0.000", invC) + " ortho=" + orthoB.ToString("0.00", invC) + "->" + orthoZ.ToString("0.00", invC));
            cc.ExternalZoom(Mathf.Min(cc.MaxZoomSize, orthoB * 1.35f), null);
            yield return WaitFrames(3);
            yield return R124ShotPng("shadow_zoom_out.png", 1280, 720);
            cc.ExternalZoom(orthoB, null);
            yield return WaitFrames(2);

            // cloud motion independent of camera speed and sim pause
            if (R5TimeControl.Scale != 0f) yield return R123SetSpeed(0);
            yield return WaitFrames(3);
            double et0 = e != null ? e.t : 0;
            Vector2 oA = cs.LayerOffset(0); float rtA = Time.unscaledTime;
            yield return WaitReal(1.4f);
            Vector2 oB = cs.LayerOffset(0); float rtB = Time.unscaledTime;
            float dt1 = Mathf.Max(0.01f, rtB - rtA);
            Vector2 rateStill = (oB - oA) / dt1;
            Vector2 panStart = cc.ExternalPosition;
            Vector2 oC = cs.LayerOffset(0); float rtC = Time.unscaledTime;
            float panT = Time.unscaledTime + 1.4f;
            bool dirFlag = true;
            while (Time.unscaledTime < panT)
            {
                cc.ExternalPan(new Vector2(dirFlag ? 18f : -18f, dirFlag ? 6f : -6f));
                dirFlag = !dirFlag;
                yield return null;
            }
            Vector2 oD = cs.LayerOffset(0); float rtD = Time.unscaledTime;
            float dt2 = Mathf.Max(0.01f, rtD - rtC);
            Vector2 ratePan = (oD - oC) / dt2;
            double et1 = e != null ? e.t : 0;
            float offMag = (oD - oC).magnitude;
            bool rateOk = rateStill.magnitude > 1e-4f && Vector2.Distance(rateStill, ratePan) / Mathf.Max(1e-6f, rateStill.magnitude) < 0.25f;
            Check("r1241 shadows cloud motion independent of camera speed", rateOk && Math.Abs(et1 - et0) < 1e-5,
                "stillRate=" + rateStill.magnitude.ToString("0.00000", invC) + " panRate=" + ratePan.magnitude.ToString("0.00000", invC) + " offΔ=" + offMag.ToString("0.00000", invC) + " simTΔ=" + Math.Abs(et1 - et0).ToString("0.000000", invC));
            rows.Add("cloud_rate," + cc.ExternalPosition.x.ToString("0.000", invC) + "," + cc.ExternalPosition.y.ToString("0.000", invC) + "," + cc.ExternalOrthoSize.ToString("0.000", invC) + ",0,0,0,0,0,0,0,0,0,"
                + ratePan.x.ToString("0.00000", invC) + "," + ratePan.y.ToString("0.00000", invC));

            // UI not tinted: cloud on/off diff in UI region ~0, map region > 0
            Vector2 camKeep = cc.ExternalPosition;
            cc.ExternalPanByWorld(panStart - camKeep);
            yield return WaitFrames(3);
            yield return BeginRt(1280, 720);
            yield return WaitFrames(3);
            RectTransform pill = ui.topBar != null ? ui.topBar.GetBarRect(0) : null;
            Rect uiRect = pill != null && uiCam != null ? R1241UiRectInRt(pill, 1280, 720, uiCam) : new Rect(0, 0, 1, 1);
            yield return Grab("shadow_cloud_on.png");
            bool wasActive = cs.gameObject.activeSelf;
            cs.gameObject.SetActive(false);
            yield return WaitFrames(3);
            yield return Grab("shadow_cloud_off.png");
            cs.gameObject.SetActive(wasActive);
            yield return WaitFrames(2);
            yield return EndRt();
            Texture2D ton = R1241LoadPng(Path.Combine(outDir, "shadow_cloud_on.png"));
            Texture2D toff = R1241LoadPng(Path.Combine(outDir, "shadow_cloud_off.png"));
            float uiMean = 999f, uiMax = 999f, mapMean = 0f, mapMax = 0f;
            if (ton != null && toff != null && ton.width == toff.width && ton.height == toff.height)
            {
                int w = ton.width, h = ton.height;
                Color32[] pa = ton.GetPixels32(), pb = toff.GetPixels32();
                Rect inner = new Rect(uiRect.xMin + uiRect.width * 0.25f, uiRect.yMin + uiRect.height * 0.25f, uiRect.width * 0.5f, uiRect.height * 0.5f);
                float[] du = R1241RegionDiff(pa, pb, w, h, inner);
                Rect mapR = new Rect(w * 0.28f, h * 0.18f, w * 0.44f, h * 0.42f);
                float[] dm = R1241RegionDiff(pa, pb, w, h, mapR);
                uiMean = du[0]; uiMax = du[1]; mapMean = dm[0]; mapMax = dm[1];
            }
            if (ton != null) UnityEngine.Object.Destroy(ton);
            if (toff != null) UnityEngine.Object.Destroy(toff);
            Check("r1241 shadows UI not tinted by world clouds", uiMean <= 0.15f && uiMax <= 2f, "uiMean=" + uiMean.ToString("0.000", invC) + " uiMax=" + uiMax + " uiPxRect=" + uiRect);
            Check("r1241 shadows clouds visibly affect world map", mapMean > 0.25f && mapMax > 8f, "mapMean=" + mapMean.ToString("0.000", invC) + " mapMax=" + mapMax);

            // soft contact shadow direction: top-left light -> bottom-right offset
            BuildingInstance[] insts = UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int shadows = 0, dirOk = 0, trees = 0, treesOk = 0;
            foreach (BuildingInstance bi in insts)
            {
                if (bi == null) continue;
                Transform sh = bi.transform.Find("R54SoftShadow");
                if (sh == null) continue;
                shadows++;
                Vector3 lp = sh.localPosition;
                bool ok = lp.x > 0.0005f && lp.y < -0.0005f;
                if (ok) dirOk++;
                BuildingData bd = bi.GetBuildingData();
                if (bd != null && bd.buildingType == BuildingType.Decoration)
                {
                    trees++;
                    if (ok) treesOk++;
                }
            }
            Check("r1241 shadows contact shadow direction bottom-right", shadows > 0 && dirOk == shadows && (trees == 0 || treesOk == trees), "shadows=" + shadows + " dirOk=" + dirOk + " trees=" + trees + " treesOk=" + treesOk);
            bool layersOn = true;
            for (int i = 0; i < cs.LayerCount; i++)
            {
                if (cs.LayerSortingOrder(i) < 1000 || cs.LayerWorldSize(i).x < 5f) layersOn = false;
            }
            Check("r1241 shadows not disabled globally", layersOn && shadows > 0, "layers=" + cs.LayerCount + " shadows=" + shadows);
            yield return R124ShotPng("shadow_final.png", 1280, 720);
            try { File.WriteAllText(Path.Combine(outDir, "shadow_samples.csv"), string.Join("\n", rows.ToArray()) + "\n", new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1241Shadows] panErr=" + panErr.ToString("0.000", invC) + " uiMean=" + uiMean.ToString("0.000", invC) + " mapMean=" + mapMean.ToString("0.000", invC) + " shadows=" + shadows);
        }
    }
}
