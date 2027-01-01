using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using EconomyR3;
using TMPro;
using UnityEngine;

namespace MobileUIR5
{
    // R12.4.2 F13 掉落：三类资源、合并领取、重叠拾取、冻结到数字动画结束、恢复原速。
    public partial class R5ScenarioRunner
    {
        private string R1242VisQty(int i)
        {
            if (ui == null || ui.dropLayer == null) return "";
            RectTransform vr = ui.dropLayer.VisRoot(i);
            if (vr == null) return "";
            Transform q = vr.Find("Qty");
            TextMeshProUGUI t = q != null ? q.GetComponent<TextMeshProUGUI>() : null;
            return t != null ? t.text : "";
        }

        private bool R1242ClickVis(int i, string id)
        {
            if (ui == null || ui.dropLayer == null) return false;
            RectTransform vr = ui.dropLayer.VisRoot(i);
            Vector2 c;
            if (vr == null || !ui.RectCenterSafe(vr, out c)) return false;
            return ClickSafe(id, c);
        }

        private IEnumerator R1242WaitSettled(float maxSec, Action<bool> sample)
        {
            float t0 = Time.unscaledTime;
            while ((ui.dropLayer.FlightActive || (ui.topBar != null && ui.topBar.AnyPulseActive)) && Time.unscaledTime - t0 < maxSec)
            {
                if (sample != null) sample(true);
                yield return null;
            }
            if (sample != null) sample(false);
            yield return null;
        }

        private IEnumerator R1242SingleDrop(ER3Engine e, ER3Building src, string res, double amount, int speed, string tag)
        {
            R5TimeControl.SetIndex(speed);
            if (ui.topBar != null) ui.topBar.RefreshSpeedBadge();
            yield return R123PanToCell(src.x, src.y, src.w, src.h, null, 3f);
            yield return WaitFrames(2);
            int idBefore = e.next_drop_id;
            var d = e.CreateDrop(res, amount, src.uid, src.bid, res == "xp" ? "build" : "residence", "", src.x, src.y);
            yield return WaitReal(0.45f);
            yield return null;
            int visBefore = ui.dropLayer.VisibleDropCount;
            bool clicked = R1242ClickVis(0, "r1242-drop-" + tag);
            double f0 = e.funds, s0 = e.stock, x0 = e.xp;
            double t0 = e.t, timer0 = GameManager.Instance.DayTimeRemaining;
            yield return null;
            int freezeSeen = R5TimeControl.FreezeCount;
            bool pulseSeen = false, clockDrift = false, timerDrift = false, freezeClockOk = true;
            Vector2 target = Vector2.zero; int phaseSeen = -1; string resSeen = null;
            float tw = Time.unscaledTime;
            while ((ui.dropLayer.FlightActive || (ui.topBar != null && ui.topBar.AnyPulseActive)) && Time.unscaledTime - tw < 3f)
            {
                if (R5TimeControl.FreezeCount > freezeSeen) freezeSeen = R5TimeControl.FreezeCount;
                if (ui.topBar != null && ui.topBar.AnyPulseActive) pulseSeen = true;
                if (Math.Abs(e.t - t0) > 1e-6) clockDrift = true;
                if (Math.Abs(GameManager.Instance.DayTimeRemaining - timer0) > 1e-3) timerDrift = true;
                if (R5TimeControl.Scale != 0f) freezeClockOk = false;
                if (ui.dropLayer.TryGetFlightInfo(0, out target, out phaseSeen, out resSeen) && phaseSeen == 1)
                {
                    if (ui.topBar.AnyPulseActive && R5TimeControl.FreezeCount <= 0) freezeClockOk = false;
                }
                yield return null;
            }
            yield return WaitReal(0.05f);
            RectTransform bar = ui.topBar != null ? ui.topBar.GetBarRect(R5DropArt.BarIndex(res)) : null;
            Vector2 bc = Vector2.zero; bool hasBar = bar != null && ui.RectCenterSafe(bar, out bc);
            float barErr = hasBar ? Vector2.Distance(bc, target) : 999f;
            double df = e.funds - f0, ds = e.stock - s0, dxp = e.xp - x0;
            double got = res == "funds" ? df : (res == "goods" ? ds : dxp);
            bool creditedOnce = Math.Abs(got - amount) < 1e-4 && !e.HasPendingDrops && e.PendingDropCount == 0;
            float scaleEnd = R5TimeControl.Scale;
            float wantScale = speed == 2 ? 2f : (speed == 1 ? 1f : 0f);
            Check("r1242 drop " + tag + " " + res + " credited once to bar",
                clicked && visBefore == 1 && creditedOnce && resSeen == res && (phaseSeen == 1 || phaseSeen == 0 || target != Vector2.zero) && barErr < 1.5f,
                "clicked=" + clicked + " vis=" + visBefore + " got=" + got.ToString("0.###", CultureInfo.InvariantCulture) + " want=" + amount.ToString("0.###", CultureInfo.InvariantCulture)
                + " pending=" + e.PendingDropCount + " res=" + resSeen + " barErr=" + barErr.ToString("0.00", CultureInfo.InvariantCulture) + " barIdx=" + R5DropArt.BarIndex(res));
            Check("r1242 drop " + tag + " frozen until pulse end then restores speed",
                freezeSeen >= 1 && pulseSeen && !clockDrift && !timerDrift && freezeClockOk && R5TimeControl.FreezeCount == 0
                && R5TimeControl.SpeedIndex == speed && Math.Abs(R5TimeControl.Scale - wantScale) < 1e-4f && scaleEnd == wantScale,
                "freezeSeen=" + freezeSeen + " pulseSeen=" + pulseSeen + " clockDrift=" + clockDrift + " timerDrift=" + timerDrift
                + " freezeClockOk=" + freezeClockOk + " freezeEnd=" + R5TimeControl.FreezeCount + " idx=" + R5TimeControl.SpeedIndex
                + " scale=" + R5TimeControl.Scale + " startId=" + idBefore + " dropId=" + (d != null ? d.id : -1));
        }

        private IEnumerator RunR1242Drop()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            f9Report.Clear(); f9Shots.Clear();
            yield return F9Wait(() => F9FindComp("WaterlineMenuController") != null, 60f);
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui = R5MobileUI.Instance;
            ui.touch.InjectMode = true;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1242 drop ready", gm != null && e != null && ui != null && !PrologueBridge.TutorialActive && ui.dropLayer != null && ui.topBar != null, "");
            if (gm == null || e == null || ui == null || ui.dropLayer == null || ui.topBar == null) yield break;
            ER3Building src = null;
            foreach (ER3Building b in e.buildings)
                if (b != null && b.state == 1 && b.bid != "fountain" && b.bid != "road") { src = b; break; }
            Check("r1242 drop source building", src != null, src != null ? src.bid + "#" + src.uid : "none");
            if (src == null) yield break;
            R5TimeControl.SetIndex(0);
            yield return R1237SkipIntro(ui);

            // 1) 三类资源单条掉落：金币/货物/经验，分别验证入账与冻结
            yield return R1242SingleDrop(e, src, "funds", 6.0, 0, "funds0x");
            yield return R1242SingleDrop(e, src, "goods", 4.0, 1, "goods1x");
            yield return R1242SingleDrop(e, src, "xp", 2.0, 2, "xp2x");

            // 2) 同源同资源多条合并：显示合计，点击一次全部入账
            R5TimeControl.SetIndex(0);
            if (ui.topBar != null) ui.topBar.RefreshSpeedBadge();
            yield return R123PanToCell(src.x, src.y, src.w, src.h, null, 3f);
            yield return WaitFrames(2);
            e.CreateDrop("funds", 3.5, src.uid, src.bid, "residence", "", src.x, src.y);
            e.CreateDrop("funds", 4.5, src.uid, src.bid, "residence", "", src.x, src.y);
            yield return WaitReal(0.45f);
            yield return null;
            string qty = R1242VisQty(0);
            string wantQty = R5DropArt.Qty("funds", 8.0);
            bool oneVis = ui.dropLayer.VisibleDropCount == 1;
            Check("r1242 drop merged group shows summed label", oneVis && qty == wantQty,
                "vis=" + ui.dropLayer.VisibleDropCount + " qty=" + qty + " want=" + wantQty + " pending=" + e.PendingDropCount);
            double fg0 = e.funds;
            bool cg = R1242ClickVis(0, "r1242-drop-group");
            yield return null;
            int freezes = 0;
            float tg = Time.unscaledTime;
            while ((ui.dropLayer.FlightActive || ui.topBar.AnyPulseActive) && Time.unscaledTime - tg < 3f)
            {
                if (R5TimeControl.FreezeCount > freezes) freezes = R5TimeControl.FreezeCount;
                yield return null;
            }
            yield return WaitReal(0.05f);
            Check("r1242 drop merged click credits every pending drop once",
                cg && Math.Abs((e.funds - fg0) - 8.0) < 1e-4 && !e.HasPendingDrops && e.PendingDropCount == 0 && freezes == 1 && R5TimeControl.FreezeCount == 0,
                "clicked=" + cg + " fundsΔ=" + (e.funds - fg0).ToString("0.###", CultureInfo.InvariantCulture) + " pending=" + e.PendingDropCount + " freezes=" + freezes);

            // 3) 重叠拾取：第一笔仍在飞行时点击第二笔，冻结计数叠加，全部结束后恢复原速
            R5TimeControl.SetIndex(2);
            if (ui.topBar != null) ui.topBar.RefreshSpeedBadge();
            yield return null;
            e.CreateDrop("funds", 2.5, src.uid, src.bid, "residence", "", src.x, src.y);
            e.CreateDrop("goods", 3.5, src.uid, src.bid, "residence", "", src.x, src.y);
            yield return WaitReal(0.45f);
            yield return null;
            bool twoVis = ui.dropLayer.VisibleDropCount == 2;
            double fo0 = e.funds, go0 = e.stock, to0 = e.t;
            bool c1d = R1242ClickVis(0, "r1242-drop-overlap1");
            yield return null;
            int fz1 = R5TimeControl.FreezeCount;
            int active1 = ui.dropLayer.ActiveFlightCount;
            bool c2d = R1242ClickVis(0, "r1242-drop-overlap2");
            yield return null;
            int fz2 = R5TimeControl.FreezeCount;
            int active2 = ui.dropLayer.ActiveFlightCount;
            bool clockHeld = true;
            float tov = Time.unscaledTime;
            while ((ui.dropLayer.FlightActive || ui.topBar.AnyPulseActive) && Time.unscaledTime - tov < 4f)
            {
                if (Math.Abs(e.t - to0) > 1e-6) clockHeld = false;
                yield return null;
            }
            yield return WaitReal(0.05f);
            Check("r1242 drop overlapping pickups stack freeze and restore 2x",
                twoVis && c1d && c2d && active1 == 1 && active2 >= 2 && fz1 == 1 && fz2 >= 2 && clockHeld
                && Math.Abs((e.funds - fo0) - 2.5) < 1e-4 && Math.Abs((e.stock - go0) - 3.5) < 1e-4
                && !e.HasPendingDrops && R5TimeControl.FreezeCount == 0 && Math.Abs(R5TimeControl.Scale - 2f) < 1e-4f,
                "vis=" + twoVis + " clicks=" + c1d + "," + c2d + " active=" + active1 + "->" + active2 + " freeze=" + fz1 + "->" + fz2
                + " clockHeld=" + clockHeld + " fundsΔ=" + (e.funds - fo0).ToString("0.###", CultureInfo.InvariantCulture)
                + " goodsΔ=" + (e.stock - go0).ToString("0.###", CultureInfo.InvariantCulture) + " pending=" + e.PendingDropCount
                + " freezeEnd=" + R5TimeControl.FreezeCount + " scale=" + R5TimeControl.Scale);

            // 4) 重复点击同一条不会重复入账（第一击后立即补点）
            R5TimeControl.SetIndex(1);
            if (ui.topBar != null) ui.topBar.RefreshSpeedBadge();
            yield return null;
            e.CreateDrop("funds", 1.5, src.uid, src.bid, "residence", "", src.x, src.y);
            yield return WaitReal(0.45f);
            yield return null;
            double fd0 = e.funds;
            Vector2 dc = Vector2.zero;
            RectTransform vr0 = ui.dropLayer.VisRoot(0);
            bool hasC = vr0 != null && ui.RectCenterSafe(vr0, out dc);
            bool k1 = hasC && ClickSafe("r1242-drop-double1", dc);
            bool k2 = hasC && ClickSafe("r1242-drop-double2", dc);
            yield return null;
            yield return R1242WaitSettled(3f, null);
            yield return WaitReal(0.05f);
            Check("r1242 drop rapid double click charges once",
                k1 && k2 && Math.Abs((e.funds - fd0) - 1.5) < 1e-4 && !e.HasPendingDrops && R5TimeControl.FreezeCount == 0 && Math.Abs(R5TimeControl.Scale - 1f) < 1e-4f,
                "clicks=" + k1 + "," + k2 + " fundsΔ=" + (e.funds - fd0).ToString("0.###", CultureInfo.InvariantCulture) + " freeze=" + R5TimeControl.FreezeCount + " scale=" + R5TimeControl.Scale);
            yield return ShotWin("r1242_drop_done.png");
            Debug.Log("[R1242Drop] done claimed=" + ui.dropLayer.ClaimedCount);
        }

        // F02: 连续录制新档菜单 → 序章 → 跳过 → 岛屿 → 落地可交互
        private IEnumerator RunR1242Intro()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear();
            yield return F9Wait(() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1242 intro menu ready", ctrl != null, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            yield return WaitReal(1.8f);
            if (cam == null) cam = Camera.main;
            string rec = Path.Combine(outDir, "frames_intro_new");
            R123FrameRecorder.Begin(rec, 30, 84, 45f);
            yield return WaitReal(0.5f);
            R123FrameRecorder.Mark("menu_idle");
            yield return ShotWin("intro_menu.png");
            yield return R1241ClickNew(ctrl, "r1242-intro-new");
            R123FrameRecorder.Mark("clicked");
            yield return F9Wait(() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Prologue" && F9PrologueDir() != null, 30f);
            object dir = F9PrologueDir();
            Check("r1242 intro reaches prologue", dir != null, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            if (dir == null) { R123FrameRecorder.Stop(); yield break; }
            R123FrameRecorder.Mark("prologue_ready");
            yield return F9Wait(() => R1241Readiness.PrologueReady && R1241Curtain.Alpha <= 0.02f, 10f);
            yield return WaitReal(0.2f);
            bool sent = false;
            float ts = Time.unscaledTime;
            while (Time.unscaledTime - ts < 12f && !sent)
            {
                if (R1241Alive(dir))
                {
                    bool can = R1241Invoke(dir, "CanSkip") is bool cb && cb;
                    if (can)
                    {
                        R1241Invoke(dir, "RequestSkip", "scenario-intro");
                        sent = true;
                        R123FrameRecorder.Mark("skip_request");
                    }
                }
                yield return null;
            }
            Check("r1242 intro skip sent", sent, "sent=" + sent);
            bool sawSample = false;
            string island = "";
            float tw = Time.unscaledTime;
            while (Time.unscaledTime - tw < 25f)
            {
                string sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                if (sc == "SampleScene" && R1241Readiness.SampleSceneReady)
                {
                    if (!sawSample) { sawSample = true; R123FrameRecorder.Mark("sample_ready"); }
                    island = R1241SpriteName("island_draw_1");
                    if (R1241Curtain.Alpha <= 0.02f) break;
                }
                yield return null;
            }
            yield return WaitReal(0.6f);
            R123FrameRecorder.Mark("island_visible");
            yield return ShotWin("intro_island.png");
            Check("r1242 intro reaches island with new art", sawSample && island.Contains("island_r52_plate") && R1241Readiness.IslandApplied,
                "sample=" + sawSample + " island=" + island + " applied=" + R1241Readiness.IslandApplied);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            object handoff = F9Handoff();
            int step0 = handoff != null ? F9HStep(handoff) : -1;
            string objNow = handoff != null ? (F9Prop(handoff, "ObjectiveText") as string ?? "") : "";
            Vector2 bc = Vector2.zero;
            bool clickedBuild = BoundsCenter("action.build", out bc) && ClickSafe("r1242-intro-build", bc);
            float tw2 = Time.unscaledTime;
            while (Time.unscaledTime - tw2 < 4f)
            {
                object h3 = F9Handoff();
                R5MobileUI r5 = R5MobileUI.Instance;
                if ((h3 != null && F9HStep(h3) > step0) || (r5 != null && r5.catalog != null && r5.catalog.IsOpen)) break;
                yield return null;
            }
            object h4 = F9Handoff();
            bool inputOk = clickedBuild && ((h4 != null && F9HStep(h4) > step0) || (R5MobileUI.Instance != null && R5MobileUI.Instance.catalog != null && R5MobileUI.Instance.catalog.IsOpen));
            Check("r1242 intro interactive after landing", inputOk && !string.IsNullOrEmpty(objNow),
                "obj=" + objNow.Replace("\n", " ") + " step=" + step0 + "->" + (h4 != null ? F9HStep(h4) : -1) + " clicked=" + clickedBuild);
            R123FrameRecorder.Mark("done");
            yield return WaitReal(0.25f);
            R123FrameRecorder.Stop();
            yield return WaitReal(0.2f);
            Debug.Log("[R1242Intro] done sample=" + sawSample + " island=" + island);
        }
    }
}
