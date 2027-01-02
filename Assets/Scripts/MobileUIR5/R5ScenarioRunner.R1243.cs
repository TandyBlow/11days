using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using EconomyR3;

namespace MobileUIR5
{
    // R12.4.3 player feedback acceptance scenarios.
    public partial class R5ScenarioRunner
    {
        private static string R1243Arg(string key, string def = null)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == key) return args[i + 1];
            return def;
        }

        private static string R1243F(float v, string fmt = "0.000")
        {
            return v.ToString(fmt, CultureInfo.InvariantCulture);
        }

        private void R1243WriteCsv(string file, List<string> rows)
        {
            try
            {
                Directory.CreateDirectory(outDir);
                File.WriteAllText(Path.Combine(outDir, file), string.Join("\n", rows.ToArray()) + "\n", new UTF8Encoding(false));
            }
            catch (Exception e) { Debug.LogWarning("[R1243] write csv failed " + file + " " + e.Message); }
        }

        private readonly List<string> r1243TutProbeRows = new List<string>();
        private bool r1243TutProbeEnabled, r1243TutProbeDone;
        private string r1243TutProbePhase = "";
        private float r1243TutProbeMaxDev;
        private int r1243TutProbeFramesMoving;

        private static bool R1243BorderTouchesPlaza(int x, int y, int w, int h)
        {
            for (int i = -1; i <= w; i++)
                for (int j = -1; j <= h; j++)
                {
                    if (i >= 0 && i < w && j >= 0 && j < h) continue;
                    if (FountainZone.IsPlazaCell(x + i, y + j)) return true;
                }
            return false;
        }

        private static bool R1243FootTouchesPlaza(GridSystem grid, int x, int y, int w, int h)
        {
            for (int i = 0; i < w; i++)
                for (int j = 0; j < h; j++)
                    if (FountainZone.IsPlazaCell(x + i, y + j) || (grid != null && grid.GetGridObject(x + i, y + j) != null && R55PlazaVisual.IsCellInPlaza(grid, x + i, y + j))) return true;
            return false;
        }

        private static string R1243VpPoly(Camera c, params Vector3[] pts)
        {
            if (c == null) return "";
            string s = "";
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 v = c.WorldToViewportPoint(new Vector3(pts[i].x, pts[i].y, 0f));
                if (i > 0) s += ",";
                s += R1243F(v.x, "0.0000") + "," + R1243F(v.y, "0.0000");
            }
            return s;
        }

        private static void R1243WorldToGrid(Vector3 o, Vector3 ax, Vector3 ay, Vector2 p, out float gx, out float gy)
        {
            float dx = p.x - o.x, dy = p.y - o.y;
            float det = ax.x * ay.y - ax.y * ay.x;
            if (Mathf.Abs(det) < 1e-7f) { gx = gy = 0f; return; }
            gx = (dx * ay.y - dy * ay.x) / det;
            gy = (ax.x * dy - ax.y * dx) / det;
        }

        private IEnumerator R1243EnterDay(int day)
        {
            yield return PrepareDay(day);
            yield return WaitReal(0.45f);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            if (ui != null) yield return R1237SkipIntro(ui);
            yield return WaitReal(0.25f);
            ui = R5MobileUI.Instance;
        }

        // ======================= A: transition =======================

        private IEnumerator RunR1243Transition()
        {
            Application.runInBackground = true;
            string mode = R1243Arg("-r1241mode", "new");
            float hold = 0f;
            float.TryParse(R1243Arg("-r1243loadhold", "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out hold);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1243 transition menu ready", ctrl != null, SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            yield return WaitReal(2.2f);
            cam = Camera.main;
            object tr = F9Prop(ctrl, "Transition");
            Image fade = tr != null ? R1236Field(tr, "fade") as Image : null;
            Check("r1243 transition ready", tr != null && fade != null, "tr=" + (tr != null) + " fade=" + (fade != null) + " hold=" + R1243F(hold, "0.0"));
            if (tr == null || fade == null) yield break;
            string framesDir = Path.Combine(outDir, "frames_transition_" + mode);
            R123FrameRecorder.Begin(framesDir, 30, 80, 18f);
            yield return WaitReal(0.3f);
            R123FrameRecorder.Mark("menu_idle");
            yield return ShotWin("r1243_menu_before_" + mode + ".png");
            string targetScene = mode == "continue" ? "SampleScene" : (PrologueSwitch.Enabled ? "Prologue" : "SampleScene");
            bool clicked = false;
            if (mode == "continue") clicked = BClickContinue(ctrl, "r1243-continue");
            else
            {
                object b1 = F9CallRet(ctrl, "ButtonRef", 1);
                Button nb = b1 != null ? F9Prop(b1, "Button") as Button : null;
                clicked = nb != null && F9ClickButton(nb, "r1243-newgame");
                if (!clicked) F9Call(ctrl, "ClickButton", 1);
                if (R1241Alive(ctrl) && F9BoolProp(ctrl, "PanelOpen")) { F9Call(ctrl, "ConfirmNewGame"); clicked = true; }
            }
            R123FrameRecorder.Mark("clicked");
            Check("r1243 transition mode=" + mode + " entry clicked", clicked);
            float t0 = Time.unscaledTime;
            var inv = CultureInfo.InvariantCulture;
            var rows = new List<string> { "frame,wall_ms,time,scene,active,loading,committed,distort,cover,curtain,fade_alpha,target" };
            bool sawActive = false, sawLoading = false, sawCommit = false, doubleTried = false;
            float maxDistort = 0f, distortStart = -1f, distortPeak = -1f;
            float blackAt = -1f, switchAt = -1f, readyAt = -1f, revealDoneAt = -1f;
            int lastFrame = -1, skippedFrames = 0;
            float lastCover = 0f, coverDrop = 0f;
            bool badSwitch = false, badReveal = false, badAfter = false, fadedBeforeBlack = false, sawBlackFull = false;
            string prevScene = SceneManager.GetActiveScene().name;
            string timeline = "";
            bool islandOk = false;
            int targetStartFrame = -1, readyFrame = -1;
            while (Time.unscaledTime - t0 < 24f)
            {
                yield return new WaitForEndOfFrame();
                int fr = Time.frameCount;
                if (lastFrame >= 0 && fr != lastFrame + 1) skippedFrames += (fr - lastFrame - 1);
                lastFrame = fr;
                string scene = SceneManager.GetActiveScene().name;
                bool alive = R1241Alive(ctrl);
                bool active = alive && R1241PropB(tr, "Active");
                bool loading = alive && R1241PropB(tr, "LoadingStarted");
                bool committed = alive && R1241PropB(tr, "Committed");
                bool failed = alive && R1241PropB(tr, "Failed");
                float distort = alive ? R1241PropF(tr, "DistortStrength") : 0f;
                float cover = alive ? R1241PropF(tr, "CoverAlpha") : 0f;
                float curtain = R1241Curtain.Alpha;
                float fa = fade != null ? fade.color.a : -1f;
                string target = alive ? (F9Prop(tr, "TargetScene") as string ?? "") : targetScene;
                if (active) sawActive = true;
                if (loading) sawLoading = true;
                if (committed) sawCommit = true;
                if (committed && string.IsNullOrEmpty(timeline) && alive) timeline = F9CallRet(ctrl, "DumpEnterTimeline") as string ?? "";
                if (distort > maxDistort) maxDistort = distort;
                if (distort > 0.03f && distortStart < 0f) distortStart = Time.unscaledTime;
                if (distort > 1.30f && distortPeak < 0f) distortPeak = Time.unscaledTime;
                if (scene == "MainMenu_Waterline" && active)
                {
                    if (cover + 0.02f < lastCover) coverDrop = Mathf.Max(coverDrop, lastCover - cover);
                    lastCover = cover;
                    if (Mathf.Abs(cover - fa) > 0.04f && !fadedBeforeBlack) fadedBeforeBlack = true;
                    if (cover >= 0.999f && fa >= 0.999f && !sawBlackFull) { sawBlackFull = true; if (blackAt < 0f) blackAt = Time.unscaledTime; R123FrameRecorder.Mark("black_full"); }
                }
                rows.Add(fr + "," + R1243WallMs().ToString(inv) + "," + R1243F(Time.unscaledTime - t0) + "," + scene + ","
                    + (active ? 1 : 0) + "," + (loading ? 1 : 0) + "," + (committed ? 1 : 0) + ","
                    + R1243F(distort) + "," + R1243F(cover) + "," + R1243F(curtain) + "," + R1243F(fa) + "," + target);
                if (!doubleTried && active && alive)
                {
                    doubleTried = true;
                    if (mode != "continue") { F9Call(ctrl, "ClickButton", 1); R1241Invoke(ctrl, "OnNewGame"); }
                    else R1241Invoke(ctrl, "OnContinue");
                }
                if (scene != prevScene)
                {
                    if (prevScene == "MainMenu_Waterline")
                    {
                        switchAt = Time.unscaledTime;
                        if (!(sawCommit && sawBlackFull && curtain >= 0.999f)) badSwitch = true;
                    }
                    else if (scene != targetScene && scene != "MainMenu_Waterline") badAfter = true;
                    prevScene = scene;
                    R123FrameRecorder.Mark("scene_" + scene);
                }
                if (scene == targetScene)
                {
                    if (targetStartFrame < 0) targetStartFrame = fr;
                    bool ready = targetScene == "SampleScene" ? R1241Readiness.SampleSceneReady : R1241Readiness.PrologueReady;
                    if (!ready && curtain < 0.999f) badReveal = true;
                    if (ready && readyFrame < 0) { readyFrame = fr; readyAt = Time.unscaledTime; R123FrameRecorder.Mark("target_ready"); }
                    if (targetScene == "SampleScene" && ready && !islandOk)
                    {
                        GameObject isl = GameObject.Find("island_draw_1");
                        SpriteRenderer isr = isl != null ? isl.GetComponent<SpriteRenderer>() : null;
                        islandOk = R1241Readiness.IslandApplied && isr != null && isr.sprite != null && isr.sprite.name.Contains("island_r52_plate");
                    }
                    if (ready && curtain <= 0.001f)
                    {
                        if (revealDoneAt < 0f) { revealDoneAt = Time.unscaledTime; R123FrameRecorder.Mark("reveal_done"); }
                        if (Time.unscaledTime - revealDoneAt > 0.35f) break;
                    }
                }
                else if (sawCommit && scene != "MainMenu_Waterline") badAfter = true;
            }
            R123FrameRecorder.Mark("done");
            yield return WaitReal(0.25f);
            R123FrameRecorder.Stop();
            yield return WaitReal(0.2f);
            R1243WriteCsv("transition_frames_" + mode + (hold > 0f ? "_slow" : "") + ".csv", rows);
            if (R1241Alive(ctrl))
            {
                string tl2 = F9CallRet(ctrl, "DumpEnterTimeline") as string;
                if (!string.IsNullOrEmpty(tl2)) timeline = tl2;
            }
            try { File.WriteAllText(Path.Combine(outDir, "transition_timeline_" + mode + (hold > 0f ? "_slow" : "") + ".txt"), timeline, new UTF8Encoding(false)); } catch { }
            float expectedDistort = mode == "continue" ? 0.54f : (PrologueSwitch.Enabled ? 3.60f : 0.80f);
            float dDur = distortPeak > 0f && distortStart > 0f ? distortPeak - distortStart : -1f;
            float holdBlack = switchAt > 0f && blackAt > 0f ? switchAt - blackAt : -1f;
            int begins = R1241Count(timeline, "begin kind=");
            int commits = R1241Count(timeline, "commit kind=");
            // rows were sampled after fade/cover in same frame; collect fade ramp stats from CSV rows
            int rampVals = 0; float maxDiff = 0f;
            for (int i = 1; i < rows.Count; i++)
            {
                string[] c = rows[i].Split(',');
                if (c.Length < 12 || c[3] != "MainMenu_Waterline") continue;
                if (int.Parse(c[4]) == 0) continue;
                float cv, fa;
                float.TryParse(c[8], NumberStyles.Float, inv, out cv);
                float.TryParse(c[10], NumberStyles.Float, inv, out fa);
                float diff = Mathf.Abs(cv - fa);
                if (diff > maxDiff) maxDiff = diff;
                if (fa > 0.05f && fa < 0.95f) rampVals++;
            }
            Check("r1243 transition mode=" + mode + (hold > 0f ? " slow" : "") + " fade tracks cover gradually",
                sawActive && maxDiff < 0.05f && rampVals >= 4 && coverDrop < 0.02f && !fadedBeforeBlack,
                "maxFadeCoverDiff=" + R1243F(maxDiff, "0.0000") + " rampFrames=" + rampVals + " coverDrop=" + R1243F(coverDrop, "0.000") + " mismatchFlag=" + fadedBeforeBlack + " fade=" + R1243F(fade.color.a));
            Check("r1243 transition mode=" + mode + (hold > 0f ? " slow" : "") + " distort duration restored",
                maxDistort > 1.25f && distortPeak > 0f && dDur >= expectedDistort * 0.55f && dDur <= expectedDistort * 1.25f + 0.12f,
                "maxDistort=" + R1243F(maxDistort, "0.00") + " dur=" + R1243F(dDur, "0.00") + " expected=" + R1243F(expectedDistort, "0.00"));
            Check("r1243 transition mode=" + mode + (hold > 0f ? " slow" : "") + " black hold no skip or flash",
                sawLoading && sawCommit && blackAt > 0f && switchAt > blackAt && (hold <= 0f || holdBlack >= Mathf.Max(0.05f, hold * 0.85f)) && !badSwitch && skippedFrames == 0,
                "blackAt=" + R1243F(blackAt > 0f ? blackAt - t0 : -1f, "0.00") + " switchAt=" + R1243F(switchAt > 0f ? switchAt - t0 : -1f, "0.00")
                + " holdBlack=" + R1243F(holdBlack, "0.00") + " badSwitch=" + badSwitch + " skippedFrames=" + skippedFrames);
            Check("r1243 transition mode=" + mode + (hold > 0f ? " slow" : "") + " single commit double-click safe",
                begins == 1 && commits == 1 && sawCommit, "begins=" + begins + " commits=" + commits);
            Check("r1243 transition mode=" + mode + (hold > 0f ? " slow" : "") + " reaches target ready reveal",
                targetStartFrame >= 0 && readyFrame >= 0 && !badReveal && !badAfter && (targetScene != "SampleScene" || islandOk) && revealDoneAt > 0f,
                "scene=" + SceneManager.GetActiveScene().name + " target=" + targetScene + " start=" + targetStartFrame + " ready=" + readyFrame
                + " badReveal=" + badReveal + " badAfter=" + badAfter + " island=" + islandOk + " revealDone=" + (revealDoneAt > 0f));
            yield return ShotWin("r1243_transition_after_" + mode + ".png");
            Debug.Log("[R1243Transition] mode=" + mode + " hold=" + hold + " maxDiff=" + R1243F(maxDiff, "0.0000") + " ramp=" + rampVals + " dur=" + R1243F(dDur, "0.00"));
        }

        private static long R1243WallMs()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }

        // ======================= B/E: geometry + layers =======================

        private bool R1243CheckQuad(R123PlazaConnectors.QuadInfo q, Vector3 center, float ea, float eb, out string detail)
        {
            detail = "";
            Vector2 n = q.D - q.A;
            Vector2 n2 = q.C - q.B;
            float lenN = n.magnitude, lenN2 = n2.magnitude;
            bool parallel = lenN > 0.002f && lenN2 > 0.002f && Vector2.Dot(n / lenN, n2 / lenN2) > 0.9995f;
            bool startEdge = Vector2.Distance(q.A, q.B) > 0.03f;
            bool farEdge = Vector2.Distance(q.D, q.C) > 0.03f;
            bool shape = startEdge && farEdge && (q.plaza || parallel);
            if (q.plaza)
            {
                float ra = Mathf.Sqrt(Mathf.Pow((q.C.x - center.x) / (ea * 0.94f), 2f) + Mathf.Pow((q.C.y - center.y) / (eb * 0.94f), 2f));
                float rb = Mathf.Sqrt(Mathf.Pow((q.D.x - center.x) / (ea * 0.94f), 2f) + Mathf.Pow((q.D.y - center.y) / (eb * 0.94f), 2f));
                shape = shape && Mathf.Abs(ra - 1f) < 0.025f && Mathf.Abs(rb - 1f) < 0.025f;
                detail = "rim=" + R1243F(ra, "0.000") + "/" + R1243F(rb, "0.000");
            }
            else
            {
                detail = "buildingFar";
            }
            detail = "A=" + R1243F(q.A.x, "0.00") + "," + R1243F(q.A.y, "0.00") + " B=" + R1243F(q.B.x, "0.00") + "," + R1243F(q.B.y, "0.00")
                + " C=" + R1243F(q.C.x, "0.00") + "," + R1243F(q.C.y, "0.00") + " D=" + R1243F(q.D.x, "0.00") + "," + R1243F(q.D.y, "0.00")
                + " par=" + R1243F(parallel ? 1f : 0f, "0") + " " + detail;
            return shape;
        }

        private IEnumerator RunR1243Geometry()
        {
            Application.runInBackground = true;
            yield return WaitActive(30f);
            ui = R5MobileUI.Instance;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (cam == null) cam = Camera.main;
            yield return R1243EnterDay(9);
            e = r3 != null ? r3.engine : null;
            Check("r1243 geometry ready", ui != null && gm != null && r3 != null && e != null && cam != null, "");
            if (ui == null || e == null || cam == null) yield break;
            R6SetFunds(e, 400000);
            r3.SyncHud();
            R5TimeControl.SetIndex(0);
            ui.touch.InjectMode = true;
            yield return R123PanToCell(FountainZone.OriginX, FountainZone.OriginY, FountainZone.Width, FountainZone.Height, null, 2.5f);
            yield return WaitReal(0.35f);
            GridSystem grid = ui.Grid;
            BuildingData roadData = r3.DataFor("road", false);
            Vector3 ec; float ea = 0f, eb = 0f;
            bool ellOk = R55PlazaVisual.TryPlazaEllipse(grid, out ec, out ea, out eb);
            Check("r1243 geometry plaza ellipse", grid != null && roadData != null && ellOk, "a=" + R1243F(ea, "0.00") + " b=" + R1243F(eb, "0.00"));
            if (grid == null || roadData == null || !ellOk) yield break;
            R57RoadStyle.RefreshAllRoads();
            yield return null; yield return null;
            int rw = roadData.width, rh = roadData.height;
            int cx0 = e.fountain != null ? e.fountain.x + e.fountain.w / 2 : FountainZone.CenterX;
            int cy0 = e.fountain != null ? e.fountain.y + e.fountain.h / 2 : FountainZone.CenterY;
            var candidates = new List<int[]>();
            R1241P1CollectCandidates(e, grid, rw, rh, cx0, cy0, candidates);
            var qrows = new List<string> { "case,quad,x,y,side,plaza,road_source,ax,ay,bx,by,cx,cy,dx,dy,start_len,far_len,parallel_err,rim_a,rim_b,contains_mid" };
            var srows = new List<string> { "shot,label,vp0x,vp0y,vp1x,vp1y,vp2x,vp2y,vp3x,vp3y" };
            var inv = CultureInfo.InvariantCulture;
            int goodQuads = 0, totalQuads = 0;
            string[] tags = { "e", "n", "w", "s" };
            for (int s = 0; s < 4; s++)
            {
                int[] c = R1241P1PickSingle(candidates, s, cx0, cy0, rw, rh);
                if (c == null) { Check("r1243 geometry single " + tags[s] + " candidate", false); continue; }
                int uid = R61PlaceLive(e, "road", c[0], c[1], 0);
                e.EnsureComputed();
                R57RoadStyle.RefreshAllRoads();
                yield return null; yield return null;
                R123PlazaConnectors.QuadInfo q;
                bool hasQ = R123PlazaConnectors.TryGetQuad(c[0], c[1], s, out q);
                bool covered = R123PlazaConnectors.CoversSide(c[0], c[1], s);
                int insideSamples; string ovDetail;
                int overlap = R1241P1ConnectorOverlap(out insideSamples, out ovDetail);
                string qd = "";
                bool qOk = hasQ && R1243CheckQuad(q, ec, ea, eb, out qd);
                Vector3 startMid = new Vector3((q.A.x + q.B.x) * 0.5f, (q.A.y + q.B.y) * 0.5f, 0f);
                Vector3 dir = new Vector3(q.D.x - q.A.x, q.D.y - q.A.y, 0f);
                bool midIn = hasQ && q.plaza && R123PlazaConnectors.ContainsWorld(startMid + dir * 0.5f);
                float ra = hasQ ? Mathf.Sqrt(Mathf.Pow((q.C.x - ec.x) / (ea * 0.94f), 2f) + Mathf.Pow((q.C.y - ec.y) / (eb * 0.94f), 2f)) : -1f;
                float rb = hasQ ? Mathf.Sqrt(Mathf.Pow((q.D.x - ec.x) / (ea * 0.94f), 2f) + Mathf.Pow((q.D.y - ec.y) / (eb * 0.94f), 2f)) : -1f;
                if (hasQ)
                {
                    totalQuads++;
                    if (qOk) goodQuads++;
                    float par = Vector2.Dot((q.D - q.A).normalized, (q.C - q.B).normalized);
                    qrows.Add("single_" + tags[s] + "," + totalQuads + "," + c[0] + "," + c[1] + "," + s + "," + (q.plaza ? 1 : 0) + ",1,"
                        + R1243F(q.A.x) + "," + R1243F(q.A.y) + "," + R1243F(q.B.x) + "," + R1243F(q.B.y) + "," + R1243F(q.C.x) + "," + R1243F(q.C.y) + ","
                        + R1243F(q.D.x) + "," + R1243F(q.D.y) + "," + R1243F(Vector2.Distance(q.A, q.B)) + "," + R1243F(Vector2.Distance(q.D, q.C)) + ","
                        + R1243F(par, "0.0000") + "," + R1243F(ra) + "," + R1243F(rb) + "," + (midIn ? 1 : 0));
                }
                Check("r1243 geometry straight quad " + tags[s], uid > 0 && covered && hasQ && qOk && midIn && overlap <= 1,
                    "cell=" + c[0] + "," + c[1] + " has=" + hasQ + " covered=" + covered + " overlap=" + overlap + " mid=" + midIn + " " + qd + " " + ovDetail);
                yield return R1241P1PlazaShot("geom_" + tags[s] + ".png", grid, c[0] - 4, c[1] - 4, c[0] + rw + 4, c[1] + rh + 4, 1.05f, 960, 540);
                if (hasQ) srows.Add("geom_" + tags[s] + ".png,quad," + R1243VpPoly(cam, q.A, q.B, q.C, q.D));
                yield return R1241P1RemoveRoad(e, grid, uid);
            }
            // corner + straight pairs
            int sideA, sideB;
            int[] corner = R1241P1PickCorner(candidates, cx0, cy0, rw, rh, out sideA, out sideB);
            if (corner != null)
            {
                int uid = R61PlaceLive(e, "road", corner[0], corner[1], 0);
                e.EnsureComputed(); R57RoadStyle.RefreshAllRoads();
                yield return null; yield return null;
                int insideSamples; string ovDetail;
                int overlap = R1241P1ConnectorOverlap(out insideSamples, out ovDetail);
                R123PlazaConnectors.QuadInfo q1 = default(R123PlazaConnectors.QuadInfo), q2 = default(R123PlazaConnectors.QuadInfo);
                string d1 = "", d2 = "";
                bool ok = R123PlazaConnectors.TryGetQuad(corner[0], corner[1], sideA, out q1) && R123PlazaConnectors.TryGetQuad(corner[0], corner[1], sideB, out q2)
                    && R1243CheckQuad(q1, ec, ea, eb, out d1) && R1243CheckQuad(q2, ec, ea, eb, out d2);
                Check("r1243 geometry corner two straight quads no overlap", uid > 0 && ok && overlap <= 1, "uid=" + uid + " sides=" + sideA + "," + sideB + " d1=" + d1 + " d2=" + d2 + " overlap=" + overlap + " " + ovDetail);
                yield return R1241P1PlazaShot("geom_corner.png", grid, corner[0] - 4, corner[1] - 4, corner[0] + rw + 4, corner[1] + rh + 4, 1.05f, 960, 540);
                if (ok) { srows.Add("geom_corner.png,quadA," + R1243VpPoly(cam, q1.A, q1.B, q1.C, q1.D)); srows.Add("geom_corner.png,quadB," + R1243VpPoly(cam, q2.A, q2.B, q2.C, q2.D)); }
                yield return R1241P1RemoveRoad(e, grid, uid);
            }
            int[] sa, sb; int ss;
            if (R1241P1PickStraight(candidates, cx0, cy0, rw, rh, out sa, out sb, out ss))
            {
                int ua = R61PlaceLive(e, "road", sa[0], sa[1], 0);
                int ub = R61PlaceLive(e, "road", sb[0], sb[1], 0);
                e.EnsureComputed(); R57RoadStyle.RefreshAllRoads();
                yield return null; yield return null;
                R123PlazaConnectors.QuadInfo qa = default(R123PlazaConnectors.QuadInfo), qb = default(R123PlazaConnectors.QuadInfo); string da, db;
                bool ok = ua > 0 && ub > 0 && R123PlazaConnectors.TryGetQuad(sa[0], sa[1], ss, out qa) && R123PlazaConnectors.TryGetQuad(sb[0], sb[1], ss, out qb)
                    && R1243CheckQuad(qa, ec, ea, eb, out da) && R1243CheckQuad(qb, ec, ea, eb, out db);
                int insideSamples; string ovDetail;
                int overlap = R1241P1ConnectorOverlap(out insideSamples, out ovDetail);
                Check("r1243 geometry straight pair rectangles", ok && overlap <= 1, "overlap=" + overlap);
                yield return R1241P1PlazaShot("geom_straight.png", grid, Mathf.Min(sa[0], sb[0]) - 3, Mathf.Min(sa[1], sb[1]) - 3,
                    Mathf.Max(sa[0], sb[0]) + rw + 3, Mathf.Max(sa[1], sb[1]) + rh + 3, 1.0f, 960, 540);
                if (ok) { srows.Add("geom_straight.png,quadA," + R1243VpPoly(cam, qa.A, qa.B, qa.C, qa.D)); srows.Add("geom_straight.png,quadB," + R1243VpPoly(cam, qb.A, qb.B, qb.C, qb.D)); }
                yield return R1241P1RemoveRoad(e, grid, ua);
                yield return R1241P1RemoveRoad(e, grid, ub);
            }
            // road -> building base: place a fresh unlocked building with an inset base, add a road
            bool bqRan = false, bqOk = false;
            string bqDetail = "no candidate";
            string bqLog = "";
            int attempts = 0;
            string[] bqBids = { "grocery", "cafe", "r60_pottery", "harbor_hut", "stall" };
            foreach (string bidTry in bqBids)
            {
                if (bqRan) break;
                BuildingData bdTry = R5Data.DataFor(bidTry, false);
                if (bdTry == null) { bqLog += "|" + bidTry + ":nodata"; continue; }
                int bw = bdTry.width, bh = bdTry.height, bidAttempts = 0;
                for (int by0 = 34; by0 <= 76 && !bqRan && bidAttempts < 4; by0 += 2)
                {
                    for (int bx0 = 14; bx0 <= 48 && !bqRan && bidAttempts < 4; bx0 += 2)
                    {
                        if (R1243FootTouchesPlaza(grid, bx0, by0, bw, bh)) continue;
                        ER3Building rbld = e.Place(bidTry, bx0, by0, free: true, quiet: true, active: true, rot: 0);
                        if (rbld == null) { bqLog += "|" + bidTry + "@" + bx0 + "," + by0 + ":placefail"; continue; }
                        e.EnsureComputed();
                        R61SpawnVisual(rbld);
                        R57RoadStyle.RefreshAllRoads();
                        yield return null;
                        BuildingInstance bi = r3.InstanceForUid(rbld.uid);
                        float u0 = 0f, u1 = 0f, v0 = 0f, v1 = 0f;
                        bool baseOk = bi != null && R1236Seams.TryBuildingBaseRect(bi, bi.GetBuildingData(), out u0, out u1, out v0, out v1);
                        attempts++; bidAttempts++;
                        bqLog += "|" + bidTry + "@" + bx0 + "," + by0 + ":" + rbld.w + "x" + rbld.h + " base=" + baseOk + " uv=" + R1243F(u0, "0.00") + "/" + R1243F(u1, "0.00") + "/" + R1243F(v0, "0.00") + "/" + R1243F(v1, "0.00");
                        for (int s = 0; s < 4 && !bqRan; s++)
                        {
                            float gapCells = s == 0 ? rbld.w - u1 : s == 2 ? u0 : s == 1 ? rbld.h - v1 : v0;
                            if (!baseOk || gapCells < 0.02f) continue;
                            int tx = s == 0 ? rbld.x + rbld.w : s == 2 ? rbld.x - 1 : rbld.x + rbld.w / 2;
                            int ty = s == 1 ? rbld.y + rbld.h : s == 3 ? rbld.y - 1 : rbld.y + rbld.h / 2;
                            if (!e.CanPlace("road", tx, ty, -1, 0)) { bqLog += "|roadblock@" + tx + "," + ty; continue; }
                            if (R1243FootTouchesPlaza(grid, tx, ty, rw, rh)) continue;
                            int ruid = R61PlaceLive(e, "road", tx, ty, 0);
                            if (ruid <= 0) continue;
                            e.EnsureComputed(); R57RoadStyle.RefreshAllRoads(); R123PlazaConnectors.RefreshAll();
                            yield return null; yield return null;
                            int rs = (s + 2) % 4;
                            R123PlazaConnectors.QuadInfo rq;
                            bool hasQ = R123PlazaConnectors.TryGetQuad(tx, ty, rs, out rq);
                            bool farPlaneOk = false, lateralOk = false;
                            if (hasQ && !rq.plaza)
                            {
                                Vector3 gO = grid.GetWorldPosition(0, 0), gAx = grid.GetWorldPosition(1, 0) - gO, gAy = grid.GetWorldPosition(0, 1) - gO;
                                float cgx, cgy, dgx, dgy;
                                R1243WorldToGrid(gO, gAx, gAy, rq.C, out cgx, out cgy);
                                R1243WorldToGrid(gO, gAx, gAy, rq.D, out dgx, out dgy);
                                float farPlane, latMin, latMax, cLat, dLat;
                                if (s == 0) { farPlane = rbld.x + u1; latMin = rbld.y + v0; latMax = rbld.y + v1; cLat = cgy; dLat = dgy; farPlaneOk = Mathf.Abs(cgx - farPlane) < 0.06f && Mathf.Abs(dgx - farPlane) < 0.06f; }
                                else if (s == 2) { farPlane = rbld.x + u0; latMin = rbld.y + v0; latMax = rbld.y + v1; cLat = cgy; dLat = dgy; farPlaneOk = Mathf.Abs(cgx - farPlane) < 0.06f && Mathf.Abs(dgx - farPlane) < 0.06f; }
                                else if (s == 1) { farPlane = rbld.y + v1; latMin = rbld.x + u0; latMax = rbld.x + u1; cLat = cgx; dLat = dgx; farPlaneOk = Mathf.Abs(cgy - farPlane) < 0.06f && Mathf.Abs(dgy - farPlane) < 0.06f; }
                                else { farPlane = rbld.y + v0; latMin = rbld.x + u0; latMax = rbld.x + u1; cLat = cgx; dLat = dgx; farPlaneOk = Mathf.Abs(cgy - farPlane) < 0.06f && Mathf.Abs(dgy - farPlane) < 0.06f; }
                                lateralOk = cLat >= latMin - 0.06f && cLat <= latMax + 0.06f && dLat >= latMin - 0.06f && dLat <= latMax + 0.06f;
                            }
                            string qd = "";
                            bool qOk = hasQ && R1243CheckQuad(rq, ec, ea, eb, out qd);
                            bqDetail = "bld=" + bidTry + "@" + rbld.x + "," + rbld.y + " buid=" + rbld.uid + " road=" + tx + "," + ty + " ruid=" + ruid + " side=" + s + " roadSide=" + rs + " gap=" + R1243F(gapCells, "0.000")
                                + " has=" + hasQ + " far=" + farPlaneOk + " lat=" + lateralOk + " " + qd;
                            bqOk = ruid > 0 && hasQ && !rq.plaza && farPlaneOk && lateralOk && qOk;
                            bqRan = true;
                            yield return R1241P1PlazaShot("geom_building_road.png", grid, Mathf.Min(tx, rbld.x) - 3, Mathf.Min(ty, rbld.y) - 3,
                                Mathf.Max(tx + rw, rbld.x + rbld.w) + 3, Mathf.Max(ty + rh, rbld.y + rbld.h) + 3, 1.0f, 960, 540);
                            if (hasQ)
                            {
                                srows.Add("geom_building_road.png,quad," + R1243VpPoly(cam, rq.A, rq.B, rq.C, rq.D));
                                Vector3 g0 = grid.GetWorldPosition(tx, ty), g1 = grid.GetWorldPosition(tx + rw, ty), g2 = grid.GetWorldPosition(tx + rw, ty + rh), g3 = grid.GetWorldPosition(tx, ty + rh);
                                srows.Add("geom_building_road.png,roadcell," + R1243VpPoly(cam, g0, g1, g2, g3));
                                Vector3 b0 = grid.GetWorldPosition(rbld.x, rbld.y), b1 = grid.GetWorldPosition(rbld.x + rbld.w, rbld.y), b2 = grid.GetWorldPosition(rbld.x + rbld.w, rbld.y + rbld.h), b3 = grid.GetWorldPosition(rbld.x, rbld.y + rbld.h);
                                srows.Add("geom_building_road.png,building," + R1243VpPoly(cam, b0, b1, b2, b3));
                            }
                            yield return R1241P1RemoveRoad(e, grid, ruid);
                        }
                        if (attempts >= 16) { bqRan = true; break; }
                    }
                }
            }
            Check("r1243 geometry road to building base trapezoid/rect", bqRan && bqOk, "ran=" + bqRan + " attempts=" + attempts + " " + bqDetail + (bqRan ? "" : " log=" + bqLog));
            // layering E
            BuildManager bm = BuildManager.Instance;
            int minOrder = int.MaxValue; string minBid = "";
            float minY = 0f;
            if (bm != null && bm.buildingParent != null)
            {
                foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
                {
                    if (bi == null) continue;
                    SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
                    if (sr == null || sr.sprite == null) continue;
                    if (sr.sortingOrder < minOrder) { minOrder = sr.sortingOrder; minBid = sr.sprite.name; minY = sr.bounds.min.y; }
                }
            }
            int floorOrder = Mathf.Min(R55PlazaVisual.PlazaOrder, Mathf.Min(R55PlazaVisual.ShadowOrder, Mathf.Min(R123PlazaConnectors.SortingOrder, Mathf.Min(R1236Seams.CapOrder, R1236Seams.ApronOrder))));
            Check("r1243 layering all buildings above plaza ground layers", bm != null && minOrder > floorOrder,
                "minBuildingOrder=" + minOrder + " sprite=" + minBid + " minY=" + R1243F(minY) + " floor=" + floorOrder);
            Check("r1243 layering fountain remains visible and no-build intact", R55PlazaVisual.ActiveCount > 0 && !e.CanPlace("road", cx0, cy0, -1, 0),
                "plaza=" + R55PlazaVisual.ActiveCount);
            if (bm != null && bm.buildingParent != null)
            {
                foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
                {
                    if (bi == null) continue;
                    SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
                    if (sr != null && sr.sprite != null && sr.sortingOrder == minOrder)
                    {
                        R5TimeControl.SetIndex(0);
                        Vector3 p = bi.transform.position;
                        ui.CameraCtrl.ExternalPanByWorld(new Vector3(p.x + 0.5f - ui.CameraCtrl.ExternalPosition.x, p.y + 0.3f - ui.CameraCtrl.ExternalPosition.y, 0f));
                        yield return WaitFrames(2);
                        yield return ShotWin("layer_north.png");
                        break;
                    }
                }
            }
            // E: preview through plaza edge + tall/low buildings on plaza boundary
            BuildingData pvData = R5Data.DataFor("stall", false);
            if (pvData != null)
            {
                yield return R123StartCard("stall");
                int ex, ey;
                bool edgeFound = R123FindCell(pvData, 0, false, out ex, out ey, (x, y) => R1243BorderTouchesPlaza(x, y, pvData.width, pvData.height));
                if (edgeFound)
                {
                    yield return R123PanToCell(ex, ey, pvData.width, pvData.height, () => ui.bm.HasPreview && ui.bm.PreviewCanBuild, 5f);
                    yield return null; yield return new WaitForEndOfFrame();
                    SpriteRenderer pvsr = R1236Field(ui.bm, "previewRenderer") as SpriteRenderer;
                    int pvOrder = -9999;
                    if (pvsr != null) foreach (SpriteRenderer psr in pvsr.GetComponentsInChildren<SpriteRenderer>(true)) if (psr != null) pvOrder = Mathf.Max(pvOrder, psr.sortingOrder);
                    yield return ShotWin("layer_preview_edge.png");
                    Check("r1243 layering preview above plaza paving at edge", ui.bm.HasPreview && ui.bm.PreviewCanBuild && pvOrder > floorOrder,
                        "cell=" + ex + "," + ey + " order=" + pvOrder + " floor=" + floorOrder);
                }
                else Check("r1243 layering preview above plaza paving at edge", false, "no edge cell");
                yield return R123CleanupPlacement();
            }
            string[] eBids = { "apartment", "stall" };
            int placedE = 0, minEOrder = int.MaxValue, eMinX = 999, eMinY = 999, eMaxX = -999, eMaxY = -999;
            string eDiag = "";
            for (int k = 0; k < eBids.Length; k++)
            {
                BuildingData ed = R5Data.DataFor(eBids[k], false);
                if (ed == null) { eDiag += eBids[k] + ":nodata "; continue; }
                bool doneE = false;
                for (int y = FountainZone.OriginY - 5; y <= FountainZone.OriginY + FountainZone.Height + 5 && !doneE; y++)
                    for (int x = FountainZone.OriginX - 5; x <= FountainZone.OriginX + FountainZone.Width + 5 && !doneE; x++)
                    {
                        if (!R1243BorderTouchesPlaza(x, y, ed.width, ed.height)) continue;
                        ER3Building newB = e.Place(eBids[k], x, y, free: true, quiet: true, active: true, rot: 0);
                        if (newB == null) continue;
                        e.EnsureComputed(); R61SpawnVisual(newB);
                        BuildingInstance ei = r3.InstanceForUid(newB.uid);
                        SpriteRenderer esr = ei != null ? ei.GetComponent<SpriteRenderer>() : null;
                        int ord = esr != null ? esr.sortingOrder : -9999;
                        eDiag += eBids[k] + "@" + x + "," + y + ":ord=" + ord + " ";
                        if (esr != null && esr.enabled) placedE++;
                        minEOrder = Mathf.Min(minEOrder, ord);
                        eMinX = Mathf.Min(eMinX, x); eMinY = Mathf.Min(eMinY, y);
                        eMaxX = Mathf.Max(eMaxX, x + ed.width); eMaxY = Mathf.Max(eMaxY, y + ed.height);
                        doneE = true;
                    }
                if (!doneE) eDiag += eBids[k] + ":placefail ";
            }
            if (placedE == 2)
            {
                int sx0 = Mathf.Min(FountainZone.OriginX - 1, eMinX - 1), sy0 = Mathf.Min(FountainZone.OriginY - 1, eMinY - 1);
                int sx1 = Mathf.Max(FountainZone.OriginX + FountainZone.Width + 1, eMaxX + 1), sy1 = Mathf.Max(FountainZone.OriginY + FountainZone.Height + 1, eMaxY + 1);
                yield return R1241P1PlazaShot("layer_buildings.png", grid, sx0, sy0, sx1, sy1, 1.05f, 960, 540);
            }
            Check("r1243 layering tall and low buildings above plaza paving", placedE == 2 && minEOrder > floorOrder && !e.CanPlace("road", cx0, cy0, -1, 0),
                eDiag + "placed=" + placedE + " floor=" + floorOrder + " fountainBan=" + !e.CanPlace("road", cx0, cy0, -1, 0));
            R1243WriteCsv("geometry_quads.csv", qrows);
            R1243WriteCsv("geometry_screens.csv", srows);
            Check("r1243 geometry all quads straight 4-corner", totalQuads >= 4 && goodQuads == totalQuads, "good=" + goodQuads + "/" + totalQuads);
            Debug.Log("[R1243Geometry] quads=" + totalQuads + " good=" + goodQuads + " minOrder=" + minOrder);
        }

        // ======================= C/D: preview stability + pointer hint =======================

        private bool R1243HintActive(BuildManager bm)
        {
            RectTransform hr = R1236Field(bm, "hintRoot") as RectTransform;
            if (hr != null && hr.gameObject.activeSelf) return true;
            return GameObject.Find("PlacementHint") != null;
        }

        private IEnumerator RunR1243Preview()
        {
            Application.runInBackground = true;
            yield return WaitActive(30f);
            yield return R1243EnterDay(9);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1243 preview ready", ui != null && gm != null && e != null && cam != null, "manual=" + (e != null && e.manual));
            if (ui == null || e == null) yield break;
            ui.touch.InjectMode = true;
            R1241BuildSpeed(1);
            BuildingData stall = R5Data.DataFor("harbor_hut", false);
            Check("r1243 preview harbor_hut data", stall != null);
            if (stall == null) yield break;
            string rec = R1243Arg("-r1243rec");
            if (!string.IsNullOrEmpty(rec)) { R123FrameRecorder.Begin(rec, 30, 84, 15f); R123FrameRecorder.Mark("preview_start"); }
            yield return R123StartCard("harbor_hut");
            int px, py;
            bool cellOk = R123FindCell(stall, 0, false, out px, out py, (x, y) => !R1241BuildRoadAdj(e, x, y, stall.width, stall.height));
            if (!cellOk) cellOk = R123FindCell(stall, 0, false, out px, out py);
            Check("r1243 preview valid cell", cellOk, px + "," + py);
            if (!cellOk) yield break;
            yield return R123PanToCell(px, py, stall.width, stall.height, () => ui.bm.HasPreview && ui.bm.PreviewCanBuild, 6f);
            yield return null; yield return new WaitForEndOfFrame();
            var rows = new List<string> { "case,frame,cell,valid,has_preview,fills,verts,ok_fill,red_fill,preview_alpha,overlay_key,hint_active" };
            BuildManager bm = ui.bm;
            SpriteRenderer pv = R1236Field(bm, "previewRenderer") as SpriteRenderer;
            int sampleFrames = 0, flicker = 0, hintFrames = 0, sameCellFrames = 0, fillMissing = 0;
            string lastCell = "";
            int lastFills = -1;
            float lastAlpha = -1f;
            string firstOverlayKey = "";
            int stableDrops = 0, accentFlips = 0;
            bool lastValid = false;
            for (int i = 0; i < 36; i++)
            {
                yield return new WaitForEndOfFrame();
                Vector2 qc; bool fFill, okFill, redFill; int fills, verts;
                R1241BuildOverlay(out qc, out fFill, out okFill, out redFill, out fills, out verts);
                float alpha = pv != null ? pv.color.a : -1f;
                string cell = bm.PreviewCell.x + "," + bm.PreviewCell.y;
                bool valid = bm.PreviewCanBuild, has = bm.HasPreview;
                bool hint = R1243HintActive(bm);
                string okey = F9Prop(ui.placement, "prevOverlayKey") as string ?? "";
                if (i == 0) firstOverlayKey = okey;
                bool same = cell == lastCell && i > 0;
                if (same)
                {
                    sameCellFrames++;
                    if (has && !fFill) fillMissing++;
                    if (fills != lastFills) stableDrops++;
                    if (Mathf.Abs(alpha - lastAlpha) > 0.005f) { if (alpha > lastAlpha) accentFlips++; else stableDrops++; }
                    if (same && has && !fFill) flicker++;
                }
                if (hint) hintFrames++;
                rows.Add("stationary," + Time.frameCount + "," + cell + "," + (valid ? 1 : 0) + "," + (has ? 1 : 0) + "," + fills + "," + verts
                    + "," + (okFill ? 1 : 0) + "," + (redFill ? 1 : 0) + "," + R1243F(alpha) + "," + okey + "," + (hint ? 1 : 0));
                lastCell = cell; lastFills = fills; lastAlpha = alpha; lastValid = valid; sampleFrames++;
            }
            Check("r1243 preview stationary fill stable no pulse or flicker", sampleFrames >= 30 && sameCellFrames >= 25 && fillMissing == 0 && stableDrops == 0 && accentFlips == 0 && !R1243HintActive(bm),
                "same=" + sameCellFrames + " fillMissing=" + fillMissing + " stableDrops=" + stableDrops + " flips=" + accentFlips + " alpha=" + R1243F(pv != null ? pv.color.a : -1f) + " hint=" + (R1243HintActive(bm) ? 1 : 0));
            // drag across cells with reverse and edge stop
            Vector2 from = R123ViewportCenterPx();
            if (ui.touch.IsOverUi(from)) { Vector2 bp; if (FindBlankPoint(out bp)) from = bp; }
            int dragFrames = 0, dragBadFrames = 0, dragNoFill = 0, dragHint = 0, dragLegalityBad = 0, dragLag = 0;
            Vector2[] deltas = { new Vector2(-170f, 80f), new Vector2(170f, -80f), new Vector2(-90f, 0f) };
            for (int leg = 0; leg < deltas.Length; leg++)
            {
                Vector2 delta = deltas[leg];
                ui.touch.InjectDown(75, from);
                yield return null;
                for (int i = 1; i <= 10; i++)
                {
                    ui.touch.InjectMove(75, Vector2.Lerp(from, from + delta, i / 10f));
                    yield return new WaitForEndOfFrame();
                    Vector2 qc; bool fFill, okFill, redFill; int fills, verts;
                    R1241BuildOverlay(out qc, out fFill, out okFill, out redFill, out fills, out verts);
                    bool has = bm.HasPreview, valid = bm.PreviewCanBuild;
                    string cell = bm.PreviewCell.x + "," + bm.PreviewCell.y;
                    Vector2 exp;
                    bool gotExp = R1241BuildFootCenterSafe(ui.Grid, cam, bm.PreviewCell, bm.PreviewFootprint, out exp);
                    float boxErr = fFill && gotExp ? Vector2.Distance(qc, exp) : 999f;
                    bool bad = !has || !fFill || fills <= 0 || boxErr > 2.5f;
                    if (bad) dragBadFrames++;
                    if (!fFill) dragNoFill++;
                    if (R1243HintActive(bm)) dragHint++;
                    if (valid && !okFill) dragLegalityBad++;
                    if (boxErr > 2.5f) dragLag++;
                    rows.Add("drag,dc=" + leg + "," + cell + "," + (valid ? 1 : 0) + "," + (has ? 1 : 0) + "," + fills + "," + verts + "," + (okFill ? 1 : 0) + "," + (redFill ? 1 : 0) + "," + R1243F(pv != null ? pv.color.a : -1f) + "," + R1243F(boxErr) + "," + (R1243HintActive(bm) ? 1 : 0));
                    dragFrames++;
                }
                ui.touch.InjectUp(75, from + delta);
                from = from + delta;
                yield return null; yield return new WaitForEndOfFrame();
            }
            Check("r1243 preview drag snaps same frame and stays filled", dragFrames >= 24 && dragBadFrames == 0 && dragNoFill == 0 && dragLag == 0 && dragHint == 0 && dragLegalityBad == 0,
                "frames=" + dragFrames + " bad=" + dragBadFrames + " noFill=" + dragNoFill + " lag=" + dragLag + " hint=" + dragHint + " legalityBad=" + dragLegalityBad);
            // rotate + legality flip (valid/invalid) with hint off
            bool rotateOk = true;
            if (R1241BuildChipActive(ui.placement, "chipRotate"))
            {
                int fp0 = bm.PreviewFootprint.x * 10 + bm.PreviewFootprint.y;
                bm.ExternalRotatePreview();
                yield return new WaitForEndOfFrame();
                Vector2 qc; bool fFill, okFill, redFill; int fills, verts;
                R1241BuildOverlay(out qc, out fFill, out okFill, out redFill, out fills, out verts);
                rotateOk = fFill && fills > 0 && !R1243HintActive(bm);
                rows.Add("rotate," + Time.frameCount + "," + bm.PreviewCell.x + "," + bm.PreviewCell.y + "," + (bm.PreviewCanBuild ? 1 : 0) + "," + (bm.HasPreview ? 1 : 0) + "," + fills + "," + verts + "," + (okFill ? 1 : 0) + "," + (redFill ? 1 : 0) + "," + R1243F(pv != null ? pv.color.a : -1f) + ",fp=" + fp0 + "," + (R1243HintActive(bm) ? 1 : 0));
            }
            Check("r1243 preview rotate keeps stable fill and no hint", rotateOk, "");
            bool pointerHintOver = false;
            for (int k = 0; k < 8; k++)
            {
                yield return new WaitForEndOfFrame();
                if (R1243HintActive(bm)) pointerHintOver = true;
            }
            Check("r1243 pointer hint removed while move over empty illegal controls", !pointerHintOver && !R1243HintActive(bm) && ui.placement.ConfirmVisible && ui.placement.CancelVisible,
                "hint=" + pointerHintOver + " confirm=" + ui.placement.ConfirmVisible + " cancel=" + ui.placement.CancelVisible);
            yield return ShotWin("r1243_preview_valid.png");
            // illegal cell: move onto existing building by panning to center of a building
            ER3Building tb = null;
            foreach (ER3Building b in e.buildings) { if (b != null && b.bid != "fountain" && b.state == 1) { tb = b; break; } }
            if (tb == null) foreach (ER3Building b in e.buildings) if (b != null && b.bid != "fountain") { tb = b; break; }
            if (tb != null)
            {
                yield return R123PanToCell(tb.x, tb.y, ui.bm.PreviewFootprint.x, ui.bm.PreviewFootprint.y, () => ui.bm.HasPreview && !ui.bm.PreviewCanBuild, 5f);
                yield return null; yield return new WaitForEndOfFrame();
                Vector2 qc; bool fFill, okFill, redFill; int fills, verts;
                R1241BuildOverlay(out qc, out fFill, out okFill, out redFill, out fills, out verts);
                bool hint2 = R1243HintActive(bm);
                rows.Add("invalid," + Time.frameCount + "," + bm.PreviewCell.x + "," + bm.PreviewCell.y + ",0," + (bm.HasPreview ? 1 : 0) + "," + fills + "," + verts + ","
                    + (okFill ? 1 : 0) + "," + (redFill ? 1 : 0) + "," + R1243F(pv != null ? pv.color.a : -1f) + ",clear," + (hint2 ? 1 : 0));
                Check("r1243 preview invalid red box no hint", !bm.PreviewCanBuild && !hint2 && fFill && redFill && !okFill && !ui.placement.ConfirmInteractable,
                    "valid=" + bm.PreviewCanBuild + " hint=" + hint2 + " fill=" + fFill + " red=" + redFill + " ok=" + okFill + " confirm=" + ui.placement.ConfirmInteractable);
                yield return ShotWin("r1243_preview_invalid.png");
            }
            if (!string.IsNullOrEmpty(rec)) { R123FrameRecorder.Mark("preview_done"); yield return WaitReal(0.2f); R123FrameRecorder.Stop(); }
            R1243WriteCsv("preview_frames.csv", rows);
            // records for pointer hint regression
            Check("r1243 placement hint root stays inactive", !R1243HintActive(bm), "hint=" + R1243HintActive(bm));
        }

        // ======================= H: speed badge =======================

        private bool R1243GlyphBoundsPx(TextMeshProUGUI tmp, RectTransform badge, out float left, out float right, out float top, out float bottom,
            out float gcx, out float gcy, out float bcx, out float bcy, out float radius)
        {
            left = right = top = bottom = gcx = gcy = bcx = bcy = radius = 0f;
            if (tmp == null || badge == null) return false;
            tmp.ForceMeshUpdate();
            TMP_TextInfo ti = tmp.textInfo;
            if (ti == null || ti.meshInfo == null) return false;
            Canvas canvas = tmp.canvas;
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            int n = 0;
            for (int m = 0; m < ti.meshInfo.Length; m++)
            {
                Vector3[] vs = ti.meshInfo[m].vertices;
                if (vs == null) continue;
                for (int i = 0; i + 3 < vs.Length; i += 4)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 w = tmp.transform.TransformPoint(vs[i + k]);
                        Vector2 sp = RectTransformUtility.WorldToScreenPoint(uiCam, w);
                        if (sp.x < minX) minX = sp.x;
                        if (sp.x > maxX) maxX = sp.x;
                        if (sp.y < minY) minY = sp.y;
                        if (sp.y > maxY) maxY = sp.y;
                    }
                    n++;
                }
            }
            if (n == 0) return false;
            Vector3 bc = badge.TransformPoint(badge.rect.center);
            Vector2 bs = RectTransformUtility.WorldToScreenPoint(uiCam, bc);
            float r = badge.rect.width * 0.5f * Mathf.Abs(badge.lossyScale.x);
            bcx = bs.x; bcy = bs.y; radius = r;
            gcx = (minX + maxX) * 0.5f; gcy = (minY + maxY) * 0.5f;
            left = minX - (bs.x - r); right = (bs.x + r) - maxX;
            top = (bs.y + r) - maxY; bottom = minY - (bs.y - r);
            return true;
        }

        private IEnumerator RunR1243Speed()
        {
            Application.runInBackground = true;
            yield return WaitActive(30f);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            yield return R1243EnterDay(9);
            ui = R5MobileUI.Instance;
            Check("r1243 speed ready", ui != null && ui.topBar != null, "");
            if (ui == null || ui.topBar == null) yield break;
            ui.touch.InjectMode = true;
            yield return R123SetSpeed(1);
            var rows = new List<string> { "state,label,font_size,char_spacing,glyph_left_px,glyph_right_px,glyph_top_px,glyph_bottom_px,glyph_cx,glyph_cy,badge_cx,badge_cy,center_err_px,badge_diameter_px,hit_w,hit_h,hit_x,hit_y,hit_err_px,screen" };
            var inv = CultureInfo.InvariantCulture;
            var bm = ui.topBar;
            var seenLabels = new List<string>();
            Dictionary<string, Vector2> badgeCenters = new Dictionary<string, Vector2>();
            bool allOk = true, stableCenters = true, hitOk = true;
            string diag = "", hitDiag = "";
            int[] order = { 1, 2, 0 };
            for (int oi = 0; oi < order.Length; oi++)
            {
                int idx = order[oi];
                yield return R1241BuildClickSpeed(idx);
                yield return null; yield return new WaitForEndOfFrame();
                string label = R5TimeControl.Label;
                TextMeshProUGUI tmp = bm.SpeedBadgeText;
                RectTransform rect = bm.SpeedBadgeRect;
                RectTransform badge = rect != null ? rect.parent as RectTransform : null;
                float l, r, t, b, gcx, gcy, bcx, bcy, rad;
                bool got = R1243GlyphBoundsPx(tmp, badge, out l, out r, out t, out b, out gcx, out gcy, out bcx, out bcy, out rad);
                float dErr = Mathf.Sqrt((gcx - bcx) * (gcx - bcx) + (gcy - bcy) * (gcy - bcy));
                Component speedBtn = R1236Field(ui.topBar, "speedBtn") as Component;
                RectTransform hitRt = speedBtn != null ? speedBtn.transform as RectTransform : null;
                Rect hr = default(Rect);
                bool hasHit = ui.RectSafe(hitRt, out hr);
                Vector2 hs = hasHit ? ui.SafeToScreen(hr.center) : Vector2.zero;
                Rect br = default(Rect);
                bool hasBadge = ui.RectSafe(badge, out br);
                float hitErr = hasHit && hasBadge ? Vector2.Distance(ui.SafeToScreen(br.center), hs) : 999f;
                float hitW = hasHit ? hr.width : 0f;
                float hitH = hasHit ? hr.height : 0f;
                if (!seenLabels.Contains(label)) seenLabels.Add(label);
                if (got)
                {
                    rows.Add("cycle" + idx + "," + label + "," + R1243F(tmp.fontSize, "0.0") + "," + R1243F(tmp.characterSpacing, "0.0") + "," + R1243F(l, "0.00") + "," + R1243F(r, "0.00") + ","
                        + R1243F(t, "0.00") + "," + R1243F(b, "0.00") + "," + R1243F(gcx, "0.00") + "," + R1243F(gcy, "0.00") + "," + R1243F(bcx, "0.00") + "," + R1243F(bcy, "0.00") + ","
                        + R1243F(dErr, "0.00") + "," + R1243F(rad * 2f, "0.00") + "," + R1243F(hitW, "0.00") + "," + R1243F(hitH, "0.00") + "," + R1243F(hs.x, "0.00") + "," + R1243F(hs.y, "0.00") + ","
                        + R1243F(hitErr, "0.00") + "," + Screen.width + "x" + Screen.height);
                }
                float minD = Screen.width < 800 ? 16f : 20f;
                bool ok = got && label == R5TimeControl.Label && l >= 1.5f && r >= 1.5f && t >= 0f && b >= 0f && dErr <= 1.5f && rad * 2f >= minD && tmp.fontSize <= 22f * ui.Meta.u && tmp.characterSpacing <= -1f;
                if (!ok) allOk = false;
                if (!badgeCenters.ContainsKey(label)) badgeCenters[label] = new Vector2(bcx, bcy);
                else if ((badgeCenters[label] - new Vector2(bcx, bcy)).magnitude > 0.5f) stableCenters = false;
                bool hitContainsBadge = hasHit && hasBadge && hr.xMin <= br.xMin + 0.5f && hr.xMax >= br.xMax - 0.5f && hr.yMin <= br.yMin + 0.5f && hr.yMax >= br.yMax - 0.5f;
                bool centerInside = hasHit && hasBadge && hr.Contains(br.center);
                bool hOk = hasHit && hasBadge && centerInside && hitW >= rad * 4f && hitH >= rad * 4f && Mathf.Abs(hitW - hitH) < 0.5f;
                if (!hOk) hitOk = false;
                hitDiag += label + ":hit=" + R1243F(hitW, "0.0") + "x" + R1243F(hitH, "0.0") + "/contains=" + hitContainsBadge + "/center=" + centerInside
                    + "/hr=" + R1243F(hr.xMin, "0.0") + "," + R1243F(hr.yMin, "0.0") + ".." + R1243F(hr.xMax, "0.0") + "," + R1243F(hr.yMax, "0.0")
                    + "/br=" + R1243F(br.xMin, "0.0") + "," + R1243F(br.yMin, "0.0") + ".." + R1243F(br.xMax, "0.0") + "," + R1243F(br.yMax, "0.0") + " ";
                diag += label + ":L" + R1243F(l, "0.0") + "/R" + R1243F(r, "0.0") + "/T" + R1243F(t, "0.0") + "/B" + R1243F(b, "0.0") + "/E" + R1243F(dErr, "0.00") + "/D" + R1243F(rad * 2f, "0.0") + " ";
                yield return ShotWin("r1243_speed_" + oi + ".png");
                ui.OpenSettings();
                yield return WaitReal(0.25f);
                bool opened = OverlayPanels.SettingsVisible;
                if (opened) yield return ShotWin("r1243_speed_settings_" + oi + ".png");
                ui.HandleBack();
                yield return WaitReal(0.22f);
                yield return null; yield return new WaitForEndOfFrame();
                bool closed = !OverlayPanels.SettingsVisible;
                float l2, r2, t2, b2, gcx2, gcy2, bcx2, bcy2, rad2;
                bool got2 = R1243GlyphBoundsPx(bm.SpeedBadgeText, bm.SpeedBadgeRect != null ? bm.SpeedBadgeRect.parent as RectTransform : null, out l2, out r2, out t2, out b2, out gcx2, out gcy2, out bcx2, out bcy2, out rad2);
                float dErr2 = Mathf.Sqrt((gcx2 - bcx2) * (gcx2 - bcx2) + (gcy2 - bcy2) * (gcy2 - bcy2));
                bool same = got && got2 && Mathf.Abs(l2 - l) < 0.5f && Mathf.Abs(r2 - r) < 0.5f && Mathf.Abs(gcx2 - gcx) < 0.5f && Mathf.Abs(gcy2 - gcy) < 0.5f && R5TimeControl.Label == label;
                rows.Add("settings_toggle_" + idx + "," + label + "," + R1243F(bm.SpeedBadgeText != null ? bm.SpeedBadgeText.fontSize : 0f, "0.0") + "," + R1243F(bm.SpeedBadgeText != null ? bm.SpeedBadgeText.characterSpacing : 0f, "0.0") + ","
                    + R1243F(l2, "0.00") + "," + R1243F(r2, "0.00") + "," + R1243F(t2, "0.00") + "," + R1243F(b2, "0.00") + "," + R1243F(gcx2, "0.00") + "," + R1243F(gcy2, "0.00") + "," + R1243F(bcx2, "0.00") + "," + R1243F(bcy2, "0.00") + ","
                    + R1243F(dErr2, "0.00") + "," + R1243F(rad2 * 2f, "0.00") + "," + R1243F(hitW, "0.00") + "," + R1243F(hitH, "0.00") + "," + R1243F(hs.x, "0.00") + "," + R1243F(hs.y, "0.00") + ","
                    + R1243F(hitErr, "0.00") + "," + Screen.width + "x" + Screen.height);
                if (!(opened && closed && same)) { allOk = false; diag += "[settingsFail:" + label + "] "; }
            }
            R1243WriteCsv("speed_metrics.csv", rows);
            Check("r1243 speed labels 0x 1x 2x all seen", seenLabels.Count == 3 && seenLabels.Contains("0×") && seenLabels.Contains("1×") && seenLabels.Contains("2×"), string.Join(",", seenLabels.ToArray()));
            Check("r1243 speed badge glyphs inside circle optically centered stable", allOk && stableCenters, diag);
            Check("r1243 speed badge hit area preserved", hitOk, hitDiag);
        }

        // ======================= F: tutorial glow probe =======================

        private IEnumerator R1243ProbeGlow(object handoff, int uid)
        {
            r1243TutProbeDone = true;
            r1243TutProbePhase = "BuildHouse";
            object host = R1236Field(handoff, "host");
            RawImage glowImg = host != null ? R1236Field(host, "glow") as RawImage : null;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingInstance inst = r3 != null ? r3.InstanceForUid(uid) : null;
            Camera c = Camera.main;
            if (host == null || glowImg == null || inst == null || c == null) yield break;
            var inv = CultureInfo.InvariantCulture;
            string rec = R1243Arg("-r1243rec");
            if (!string.IsNullOrEmpty(rec)) { R123FrameRecorder.Begin(rec, 30, 84, 12f); R123FrameRecorder.Mark("glow_probe"); }
            Vector2 lastCam = new Vector2(c.transform.position.x, c.transform.position.y);
            Bounds vb;
            R123ConstructionVisual.VisibleTopWorld(inst, out vb);
            if (vb.size.x < 0.001f || vb.size.y < 0.001f) vb = new Bounds(inst.transform.position, Vector3.one * 0.5f);
            System.Func<Vector2> glowCenter = () =>
            {
                RectTransform grt = glowImg.rectTransform;
                Vector3 gw = grt.TransformPoint(grt.rect.center);
                Canvas gc = glowImg.canvas;
                Camera gcam = gc != null && gc.renderMode != RenderMode.ScreenSpaceOverlay ? gc.worldCamera : null;
                return RectTransformUtility.WorldToScreenPoint(gcam, gw);
            };
            System.Action<string, float> sample = (ph, o) =>
            {
                bool has = glowImg != null && glowImg.gameObject.activeInHierarchy; Vector2 glow = glowCenter();
                Vector3 sp = c.WorldToScreenPoint(vb.center);
                float dev = has ? Vector2.Distance(glow, new Vector2(sp.x, sp.y)) : 999f;
                Vector2 cp = new Vector2(c.transform.position.x, c.transform.position.y);
                float move = Vector2.Distance(cp, lastCam);
                if (move > 0.0001f) r1243TutProbeFramesMoving++;
                lastCam = cp;
                if (dev > r1243TutProbeMaxDev) r1243TutProbeMaxDev = dev;
                r1243TutProbeRows.Add(Time.frameCount + "," + R1243WallMs() + "," + ph + "," + R1243F(cp.x) + "," + R1243F(cp.y) + "," + R1243F(o)
                    + "," + R1243F(sp.x, "0.00") + "," + R1243F(sp.y, "0.00") + "," + R1243F(glow.x, "0.00") + "," + R1243F(glow.y, "0.00") + ","
                    + R1243F(glow.x - sp.x, "0.00") + "," + R1243F(glow.y - sp.y, "0.00") + "," + R1243F(dev, "0.00") + "," + R1243F(move, "0.00"));
            };
            float baseOrtho = c.orthographicSize;
            Vector2 basePos = lastCam;
            for (int i = 0; i < 2; i++) { yield return new WaitForEndOfFrame(); sample("landed", c.orthographicSize); }
            CameraController cc = ui != null ? ui.CameraCtrl : null;
            bool oldInject = ui.touch.InjectMode;
            ui.touch.InjectMode = true;
            int dragBefore = ui.touch.DragCount, pinchBefore = ui.touch.PinchCount;
            Vector2 ds = new Vector2(Screen.width * 0.24f, Screen.height * 0.70f);
            float[] fx = { 0.24f, 0.76f, 0.50f, 0.28f }, fy = { 0.70f, 0.70f, 0.82f, 0.42f };
            for (int i = 0; i < fx.Length; i++) { Vector2 q = new Vector2(Screen.width * fx[i], Screen.height * fy[i]); if (!ui.touch.IsOverUi(q)) { ds = q; break; } }
            Vector2 de = ds + new Vector2(-160f, 80f);
            ui.touch.InjectDown(140, ds);
            yield return new WaitForEndOfFrame(); sample("drag_down", c.orthographicSize);
            for (int i = 1; i <= 24; i++)
            {
                ui.touch.InjectMove(140, Vector2.Lerp(ds, de, i / 24f));
                yield return new WaitForEndOfFrame(); sample("drag_forward", c.orthographicSize);
            }
            Vector2 rev = ds + new Vector2(140f, -70f);
            for (int i = 1; i <= 14; i++)
            {
                ui.touch.InjectMove(140, Vector2.Lerp(de, rev, i / 14f));
                yield return new WaitForEndOfFrame(); sample("drag_reverse", c.orthographicSize);
            }
            ui.touch.InjectUp(140, rev);
            yield return new WaitForEndOfFrame(); sample("drag_release", c.orthographicSize);
            int drags = ui.touch.DragCount - dragBefore;
            if (cc != null)
            {
                ui.NudgeCamera(new Vector2(-110f, 58f));
                for (int i = 0; i < 28; i++) { yield return new WaitForEndOfFrame(); sample("glide_after_release", c.orthographicSize); }
                Vector2 mid = new Vector2(Screen.width * 0.5f, Screen.height * 0.46f);
                ui.touch.InjectDown(141, mid + new Vector2(-52f, 0f));
                ui.touch.InjectDown(142, mid + new Vector2(52f, 0f));
                yield return new WaitForEndOfFrame(); sample("pinch_down", c.orthographicSize);
                for (int i = 1; i <= 10; i++)
                {
                    float d = 52f + 4.2f * i;
                    ui.touch.InjectMove(141, mid + new Vector2(-d, 0f));
                    ui.touch.InjectMove(142, mid + new Vector2(d, 0f));
                    yield return new WaitForEndOfFrame(); sample("pinch_zoom", c.orthographicSize);
                }
                for (int i = 1; i <= 8; i++)
                {
                    float d = Mathf.Lerp(94f, 48f, i / 8f);
                    ui.touch.InjectMove(141, mid + new Vector2(-d, 0f));
                    ui.touch.InjectMove(142, mid + new Vector2(d, 0f));
                    yield return new WaitForEndOfFrame(); sample("pinch_back", c.orthographicSize);
                }
                ui.touch.InjectUp(141, mid + new Vector2(-48f, 0f));
                ui.touch.InjectUp(142, mid + new Vector2(48f, 0f));
                yield return new WaitForEndOfFrame(); sample("pinch_release", c.orthographicSize);
            }
            int pinches = ui.touch.PinchCount - pinchBefore;
            if (cc != null)
            {
                Vector2 curEnd = new Vector2(c.transform.position.x, c.transform.position.y);
                cc.ExternalPanByWorld(new Vector3(basePos.x - curEnd.x, basePos.y - curEnd.y, 0f));
                cc.ExternalZoom(baseOrtho);
                yield return new WaitForEndOfFrame(); sample("restore", c.orthographicSize);
            }
            ui.touch.InjectMode = oldInject;
            Check("r1243 tutorial glow probe gestures exercised", drags > 0 && (cc == null || pinches > 0), "drags=" + drags + " pinches=" + pinches + " rows=" + r1243TutProbeRows.Count);
            if (!string.IsNullOrEmpty(rec)) { R123FrameRecorder.Mark("glow_done"); yield return WaitReal(0.15f); R123FrameRecorder.Stop(); }
            Debug.Log("[R1243Tut] glow probe rows=" + r1243TutProbeRows.Count + " maxDev=" + R1243F(r1243TutProbeMaxDev, "0.00") + " moving=" + r1243TutProbeFramesMoving + " drags=" + drags + " pinches=" + pinches);
        }

        private IEnumerator RunR1243Tutorial()
        {
            Application.runInBackground = true;
            r1243TutProbeRows.Clear();
            r1243TutProbeEnabled = true;
            yield return DriveEntryFlow(false);
            yield return WaitActive(15f);
            r1243TutProbeEnabled = false;
            Check("r1243 tutorial probe ran", r1243TutProbeRows.Count > 10, "rows=" + r1243TutProbeRows.Count + " phase=" + r1243TutProbePhase);
            Check("r1243 tutorial glow frame deviation zero", r1243TutProbeMaxDev <= 1.5f && r1243TutProbeFramesMoving > 0,
                "maxDev=" + R1243F(r1243TutProbeMaxDev, "0.00") + " movingFrames=" + r1243TutProbeFramesMoving + " rows=" + r1243TutProbeRows.Count);
            var csv = new List<string> { "frame,wall_ms,phase,cam_x,cam_y,ortho,target_x,target_y,glow_x,glow_y,dx,dy,dev_px,cam_move_px" };
            csv.AddRange(r1243TutProbeRows);
            R1243WriteCsv("tutorial_frame_metrics.csv", csv);
            yield return ShotWin("r1243_tutorial_done.png");
        }

        // ======================= I: wheel host =======================

        private IEnumerator RunR1243Wheel()
        {
            Application.runInBackground = true;
            ui = null;
            yield return WaitActive(30f);
            yield return R1243EnterDay(9);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            Check("r1243 wheel ready", ui != null && ui.CameraCtrl != null && cam != null, "");
            if (ui == null || ui.CameraCtrl == null) yield break;
            R5TimeControl.SetIndex(0);
            ui.touch.InjectMode = false;
            float duration = 45f;
            float.TryParse(R1243Arg("-r1243duration", "45"), NumberStyles.Float, CultureInfo.InvariantCulture, out duration);
            string cmdPath = Path.Combine(outDir, "wheel_cmd.txt");
            string stopPath = Path.Combine(outDir, "wheel_stop.txt");
            string readyPath = Path.Combine(outDir, "wheel_ready.txt");
            float settle0 = Time.unscaledTime, sameT = 0f;
            float lastO = ui.CameraCtrl.ExternalOrthoSize;
            Vector2 lastP = ui.CameraCtrl.ExternalPosition;
            while (Time.unscaledTime - settle0 < 4f && sameT < 0.4f)
            {
                yield return new WaitForEndOfFrame();
                float o = ui.CameraCtrl.ExternalOrthoSize;
                Vector2 p = ui.CameraCtrl.ExternalPosition;
                if (Mathf.Abs(o - lastO) < 1e-4f && (p - lastP).sqrMagnitude < 1e-8f) sameT += Time.unscaledDeltaTime;
                else { sameT = 0f; lastO = o; lastP = p; }
            }
            try { File.WriteAllText(readyPath, R1243WallMs() + "\n"); } catch { }
            string rec = R1243Arg("-r1243rec");
            if (!string.IsNullOrEmpty(rec)) { R123FrameRecorder.Begin(rec, 15, 80, duration + 2f); R123FrameRecorder.Mark("wheel_start"); }
            var rows = new List<string> { "frame,wall_ms,case,focused,inside,cursor_x,cursor_y,unity_mx,unity_my,raw_wheel,ortho,delta_ortho,over_ui" };
            float prevOrtho = ui.CameraCtrl.ExternalOrthoSize;
            float t0 = Time.unscaledTime;
            string lastCase = "boot";
            bool anyAppliedOut = false, anyAppliedIn = false, sawWheelIn = false;
            string violdiag = "";
            yield return new WaitForEndOfFrame();
            while (Time.unscaledTime - t0 < duration && !File.Exists(stopPath))
            {
                string cse = lastCase;
                try { if (File.Exists(cmdPath)) { string[] ln = File.ReadAllLines(cmdPath); if (ln.Length > 0) cse = ln[0].Trim(); } } catch { }
                if (cse != lastCase) { lastCase = cse; R123FrameRecorder.Mark(cse); }
                bool focused, inside; int cx, cy;
                WindowPointerGuard.Sample(out focused, out inside, out cx, out cy);
                Vector2 mp = Input.mousePosition;
                float wheel = Input.mouseScrollDelta.y;
                float ortho = ui.CameraCtrl.ExternalOrthoSize;
                float dortho = ortho - prevOrtho;
                prevOrtho = ortho;
                bool overUi = ui.touch.IsOverUi(mp);
                if (Mathf.Abs(wheel) > 1e-4f && focused && inside && !overUi) sawWheelIn = true;
                rows.Add(Time.frameCount + "," + R1243WallMs() + "," + cse + "," + (focused ? 1 : 0) + "," + (inside ? 1 : 0) + "," + cx + "," + cy + ","
                    + R1243F(mp.x, "0.0") + "," + R1243F(mp.y, "0.0") + "," + R1243F(wheel, "0.00") + "," + R1243F(ortho, "0.0000") + "," + R1243F(dortho, "0.0000") + "," + (overUi ? 1 : 0));
                if (Mathf.Abs(dortho) > 1e-4f)
                {
                    if (!focused || !inside || overUi)
                    {
                        if (!anyAppliedOut) { anyAppliedOut = true; violdiag += cse + ":f=" + focused + ",i=" + inside + ",ui=" + overUi + ",dw=" + R1243F(wheel, "0.00") + ",do=" + R1243F(dortho, "0.0000") + " "; }
                    }
                    else if (sawWheelIn) anyAppliedIn = true;
                }
                yield return new WaitForEndOfFrame();
            }
            if (!string.IsNullOrEmpty(rec)) { R123FrameRecorder.Mark("done"); yield return WaitReal(0.2f); R123FrameRecorder.Stop(); }
            R1243WriteCsv("wheel_frames.csv", rows);
            Check("r1243 wheel no zoom while unfocused outside or over ui", !anyAppliedOut, violdiag);
            Check("r1243 wheel inside focused zooms", anyAppliedIn, "insideZoom=" + anyAppliedIn);
            Check("r1243 wheel scenario recorded frames", rows.Count > 30, "rows=" + rows.Count + " duration=" + R1243F(Time.unscaledTime - t0, "0.1"));
            Debug.Log("[R1243Wheel] rows=" + rows.Count + " anyBad=" + anyAppliedOut + " " + violdiag);
        }

        // ======================= J: art runtime audit =======================

        private IEnumerator RunR1243Art()
        {
            Application.runInBackground = true;
            yield return WaitActive(30f);
            yield return R1243EnterDay(9);
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            var rows = new List<string> { "id,data_ok,prefab,is_r116,has_placeholder_component,sprite,sprite_w,sprite_h,scale,construction_03,missing_states,status" };
            string[] ids = { "well", "apartment", "clock_tower", "ranch", "orchard", "fishery", "clinic", "market" };
            int formalOk = 0, placeholderVis = 0;
            foreach (string id in ids)
            {
                BuildingData data = r3 != null ? r3.DataFor(id, false) : null;
                GameObject prefab = data != null ? data.prefab : null;
                SpriteRenderer sr = prefab != null ? prefab.GetComponentInChildren<SpriteRenderer>(true) : null;
                bool isR116 = data != null && prefab != null && prefab.name.ToLower().Contains(id) && (prefab.name.ToLower().Contains("r116") || (data.name != null && data.name.Contains(id)));
                bool placeholderComp = false;
                if (prefab != null) placeholderComp = prefab.GetComponent("EconomyR3PlaceholderMarker") != null;
                string spName = sr != null && sr.sprite != null ? sr.sprite.name : "";
                bool placeholderSprite = spName.ToLower().Contains("placeholder") || spName.ToLower().Contains("r3placeholder") || spName == "white";
                int sw = sr != null && sr.sprite != null ? Mathf.RoundToInt(sr.sprite.rect.width) : 0;
                int sh = sr != null && sr.sprite != null ? Mathf.RoundToInt(sr.sprite.rect.height) : 0;
                float sc = sr != null ? Mathf.Abs(sr.transform.lossyScale.x) : 0f;
                bool ok = prefab != null && !placeholderComp && !placeholderSprite && sr != null && sr.sprite != null && sw >= 256 && sh >= 256;
                if (ok) formalOk++;
                if (placeholderComp || placeholderSprite) placeholderVis++;
                rows.Add(id + "," + (data != null ? 1 : 0) + "," + (prefab != null ? prefab.name : "") + "," + (isR116 ? 1 : 0) + "," + (placeholderComp ? 1 : 0) + ","
                    + spName + "," + sw + "," + sh + "," + R1243F(sc, "0.00") + ",3," + "" + "," + (ok ? "formal_mapped" : "needs_fix"));
            }
            R1243WriteCsv("art_audit.csv", rows);
            Check("r1243 art 8 formal ids mapped non-placeholder", formalOk == ids.Length && placeholderVis == 0, "ok=" + formalOk + "/8 placeholder=" + placeholderVis);
            // missing 04/05 inventory
            var mrows = new List<string> { "path,exists,status" };
            string[] targets = {
                "row_house/04","garden_cabin/04","bakery/04","apartment/04",
                "cafe/v0_o0/04","cafe/v0_o1/04","cafe/v1_o0/04","cafe/v1_o1/04","cafe/v2_o0/04","cafe/v2_o1/04",
                "coastal_restaurant/04","coastal_restaurant/05","courtyard_house/04","courtyard_house/05","villa/04","villa/05"
            };
            int missingN = 0;
            foreach (string t in targets)
            {
                bool ex = File.Exists(Path.Combine(Application.dataPath, "Resources/R123/Construction/" + t + ".png"));
                if (!ex) missingN++;
                mrows.Add(t + "," + (ex ? 1 : 0) + "," + (ex ? "present" : "missing_not_delivered"));
            }
            R1243WriteCsv("art_missing.csv", mrows);
            Check("r1243 art stage 04/05 missing list honest (no duplicate 03)", missingN == targets.Length, "missing=" + missingN + "/" + targets.Length);
        }
    }
}
