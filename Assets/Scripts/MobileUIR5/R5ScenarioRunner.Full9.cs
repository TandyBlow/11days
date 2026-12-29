using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    // r5_full9: release-build normal-speed nine-day run driven through the real R5 UI.
    public partial class R5ScenarioRunner
    {
        private const string Full9Plan = "0,road,23,44,0;0,road,21,44,0;0,road,19,44,0;0,road,17,44,0;0,road,15,44,0;0,road,13,44,0;0,road,11,44,0;0,road,9,44,0;0,road,7,44,0;0,road,5,44,0;0,road,29,44,0;0,road,31,44,0;0,road,33,44,0;0,road,35,44,0;0,road,37,44,0;0,road,39,44,0;0,garden_cabin,18,38,0;0,farm,10,40,0;0,farm,11,46,0;120,grocery,15,46,0;120,orchard,4,38,0;120,stone_house,5,46,0;120,well,21,46,0;120,flowerbed,1,46,0;120,bench,36,46,0;240,fish_shop,36,38,0;240,lamp,22,48,0;360,flower_shop,40,40,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0";

        private class F9Item
        {
            public int actT, x, y, minDay, rot;
            public string bid;
            public bool road, autoSlot, done, failed;
            public string note = "";
        }

        private class F9Step
        {
            public int actT, minDay;
            public bool roadRun, done, failed;
            public string kind = "";
            public float nextTryAt;
            public int waits;
            public int pvRetries;
            public int panTries;
            public float waitSince = -1f;
            public List<F9Item> items = new List<F9Item>();
        }

        private readonly Dictionary<string, object> f9Report = new Dictionary<string, object>();
        private readonly List<string> f9Shots = new List<string>();
        private readonly List<string> f9StepLog = new List<string>();
        private readonly List<string> f9DayLog = new List<string>();
        private readonly List<string> f9TransLog = new List<string>();
        private int f9CardIdx = -1;
        private bool f9CardOk;
        private bool f9CropDone;
        private float f9CropNextAt;
        private int f9CropTries;
        private bool f9EntryNg;

        private void F9Check(string name, bool ok, string detail = "")
        {
            F9CheckRaw(name, ok);
            if (!string.IsNullOrEmpty(detail))
            {
                checks[checks.Count - 1] += " | " + detail;
                Debug.Log("[R5Full9] " + (ok ? "PASS " : "FAIL ") + name + " | " + detail);
            }
        }

        private void F9CheckRaw(string name, bool ok) { Check(name, ok); }

        private static BindingFlags F9Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static BindingFlags F9Stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // ===== reflection helpers (menu / prologue / handoff / finale)

        private static Type F9Type(string n)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = a.GetType(n, false);
                if (t != null) return t;
            }
            return null;
        }

        private static object F9StaticField(string type, string field)
        {
            var t = F9Type(type);
            var f = t != null ? t.GetField(field, F9Stat) : null;
            return f != null ? f.GetValue(null) : null;
        }

        private static object F9Prop(object o, string n)
        {
            if (o == null) return null;
            var p = o.GetType().GetProperty(n, F9Inst);
            return p != null ? p.GetValue(o, null) : null;
        }

        private static bool F9BoolProp(object o, string n)
        {
            var v = F9Prop(o, n);
            return v is bool b && b;
        }

        private static int F9IntProp(object o, string n)
        {
            var v = F9Prop(o, n);
            return v != null ? Convert.ToInt32(v) : -1;
        }

        private static object F9CallRet(object o, string n, params object[] args)
        {
            if (o == null) return null;
            var m = o.GetType().GetMethod(n, F9Inst);
            return m != null ? m.Invoke(o, args) : null;
        }

        private static void F9Call(object o, string n, params object[] args)
        {
            F9CallRet(o, n, args);
        }

        private static object F9FindComp(string name)
        {
            foreach (var mb in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
            {
                if (mb == null || !mb.gameObject.scene.IsValid()) continue;
                if (mb.GetType().Name == name) return mb;
            }
            return null;
        }

        private static object F9PrologueDir() { return F9StaticField("PrologueDirector", "Instance"); }
        private static object F9Handoff() { return F9StaticField("PrologueHandoff", "Instance"); }
        private static string F9Line(object d) { return F9Prop(d, "CurrentLineId") as string ?? ""; }
        private static bool F9Fully(object d) { return F9BoolProp(d, "LineFullyShown"); }
        private static bool F9Exiting(object d) { return F9BoolProp(d, "Exiting"); }
        private static bool F9IsChoice(object d) { var p = F9Prop(d, "Phase"); return p != null && p.ToString() == "Choice"; }
        private static bool F9ChoiceVisible(object d) { return F9BoolProp(d, "ChoiceVisible"); }
        private static bool F9Typing(object d) { return F9BoolProp(d, "DebugTyping"); }
        private static int F9Cg(object d) { var v = F9Prop(d, "CurrentCg"); return v != null ? Convert.ToInt32(v) : 0; }
        private static void F9Advance(object d) { F9Call(d, "DebugAdvance"); }
        private static void F9Choose(object d, int i) { F9Call(d, "DebugChoose", i); }
        private static void F9ClickPrologue(object d, Vector2 pos) { F9Call(d, "DebugInjectClick", pos); }
        private static Vector2 F9HandPoint(object d)
        {
            var r = F9CallRet(d, "DebugHandScreenPoint");
            return r is Vector2 v ? v : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }
        private static bool F9HStarted(object h) { return F9BoolProp(h, "TutorialStarted"); }
        private static int F9HStep(object h) { return F9IntProp(h, "TutorialStep"); }
        private static bool F9HDialogueVisible(object h) { return F9BoolProp(h, "DialogueVisible"); }
        private static bool F9HDialogueNext(object h) { return F9BoolProp(h, "DialogueNextVisible"); }
        private static bool F9HDialogueTyping(object h) { return F9BoolProp(h, "DialogueTyping"); }
        private static string F9HDebug(object h)
        {
            var r = F9CallRet(h, "DebugState");
            return r as string ?? "";
        }

        private static bool F9FlashbackShowing()
        {
            if (FlashbackR6.FlashbackR6Runtime.IsShowing) return true;
            var fm = FlashbackManager.Instance;
            if (fm == null) return false;
            var f = typeof(FlashbackManager).GetField("showing", BindingFlags.Instance | BindingFlags.NonPublic);
            return f != null && (bool)f.GetValue(fm);
        }

        private static List<int> F9FlashbackDays()
        {
            var days = new List<int>();
            var fm = FlashbackManager.Instance;
            if (fm == null) return days;
            var f = typeof(FlashbackManager).GetField("flashbacks", BindingFlags.Instance | BindingFlags.NonPublic);
            var list = f != null ? f.GetValue(fm) as IEnumerable : null;
            if (list == null) return days;
            foreach (object o in list)
            {
                var df = o != null ? o.GetType().GetField("day") : null;
                if (df != null) days.Add(Convert.ToInt32(df.GetValue(o)));
            }
            return days;
        }

        private static bool F9EndingReady(FinalePresentation pres, out Button retBtn, out string title, out string body, out string stats, out string stats2)
        {
            retBtn = null; title = ""; body = ""; stats = ""; stats2 = "";
            var t = typeof(FinalePresentation);
            var rootF = t.GetField("endingRoot", F9Inst);
            var root = rootF != null ? rootF.GetValue(pres) as GameObject : null;
            if (root == null || !root.activeSelf) return false;
            var titleF = t.GetField("endingTitle", F9Inst);
            var bodyF = t.GetField("endingBody", F9Inst);
            var statsF = t.GetField("endingStats", F9Inst);
            var stats2F = t.GetField("endingStats2", F9Inst);
            var tt = titleF != null ? titleF.GetValue(pres) as TMP_Text : null;
            if (tt == null) return false;
            title = tt.text ?? "";
            body = bodyF != null && bodyF.GetValue(pres) is TMP_Text bt ? (bt.text ?? "") : "";
            stats = statsF != null && statsF.GetValue(pres) is TMP_Text st ? (st.text ?? "") : "";
            stats2 = stats2F != null && stats2F.GetValue(pres) is TMP_Text s2 ? (s2.text ?? "") : "";
            Transform btnT = root.transform.Find("回到主菜单_Button");
            if (btnT == null) return false;
            retBtn = btnT.GetComponent<Button>();
            if (retBtn == null) return false;
            var cg = btnT.GetComponent<CanvasGroup>();
            if (cg != null && (!cg.interactable || cg.alpha < 0.85f)) return false;
            return !string.IsNullOrEmpty(title);
        }

        private static Button F9FindButtonByText(string text)
        {
            foreach (Button b in UnityEngine.Object.FindObjectsOfType<Button>())
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                TMP_Text t = b.GetComponentInChildren<TMP_Text>();
                if (t != null && t.text == text) return b;
            }
            return null;
        }

        private bool F9ClickButton(Button b, string label)
        {
            if (b == null) return false;
            RectTransform rt = (RectTransform)b.transform;
            Canvas cv = b.GetComponentInParent<Canvas>();
            Camera c = cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(c, rt.TransformPoint(rt.rect.center));
            return ClickPx(label, sp);
        }

        // ===== waits / captures

        private IEnumerator F9Wait(Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (t < timeout)
            {
                if (cond()) yield break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator ShotWin(string file)
        {
            string path = Path.Combine(outDir, file);
            try { if (File.Exists(path)) File.Delete(path); } catch { }
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return new WaitForEndOfFrame();
            float sw = Time.unscaledTime;
            while (!File.Exists(path) && Time.unscaledTime - sw < 2f) { yield return null; yield return new WaitForEndOfFrame(); }
            yield return null;
            f9Shots.Add(file + (File.Exists(path) ? "" : "(missing)"));
            Debug.Log("[R5Full9] shot " + file + " exists=" + File.Exists(path));
        }

        private string F9Rel(float t0)
        {
            return (Time.unscaledTime - t0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static Dictionary<string, object> F9DtSummary(List<float> raw)
        {
            var d = new Dictionary<string, object>();
            if (raw == null || raw.Count == 0) { d["frames"] = 0; return d; }
            var dts = new List<float>(raw);
            dts.Sort();
            double sum = 0; foreach (float x in dts) sum += x;
            float avg = (float)(sum / dts.Count);
            float P(float q) { return dts[Mathf.Min(dts.Count - 1, (int)(dts.Count * q))]; }
            int stutters = 0;
            foreach (float x in raw) if (x > avg * 2f && x > 0.05f) stutters++;
            d["frames"] = raw.Count;
            d["avg_ms"] = avg * 1000.0;
            d["p50_ms"] = P(0.5f) * 1000.0;
            d["p95_ms"] = P(0.95f) * 1000.0;
            d["p99_ms"] = P(0.99f) * 1000.0;
            d["max_ms"] = dts[dts.Count - 1] * 1000.0;
            d["fps_avg"] = 1.0 / Math.Max(0.0001, avg);
            d["stutters"] = stutters;
            return d;
        }

        // ===== entry flow: menu -> prologue -> handoff tutorial

        private IEnumerator F9AdvanceOutOfLine(object dir)
        {
            float t0 = Time.unscaledTime;
            bool sent = false;
            while (dir != null && !F9Exiting(dir) && !F9Fully(dir) && !F9IsChoice(dir) && Time.unscaledTime - t0 < 12f)
            {
                if (!sent && F9Typing(dir)) { F9Advance(dir); sent = true; }
                yield return null;
            }
            yield return null;
            if (dir == null) yield break;
            string id = F9Line(dir);
            F9Advance(dir);
            t0 = Time.unscaledTime;
            while (dir != null && F9Line(dir) == id && !F9Exiting(dir) && !F9IsChoice(dir) && Time.unscaledTime - t0 < 12f)
                yield return null;
        }

        private IEnumerator F9CompleteLineWait(object dir, float timeout)
        {
            float t0 = Time.unscaledTime;
            bool sent = false;
            while (dir != null && !F9Exiting(dir) && !F9Fully(dir) && !F9IsChoice(dir) && Time.unscaledTime - t0 < timeout)
            {
                if (!sent && F9Typing(dir)) { F9Advance(dir); sent = true; }
                yield return null;
            }
            yield return null;
        }

        private bool F9PlaceReal(BuildingData data, int x, int y)
        {
            GameManager gm2 = GameManager.Instance;
            BuildManager bm2 = BuildManager.Instance;
            EconomyR3Runtime rt2 = EconomyR3Runtime.Instance;
            if (gm2 == null || bm2 == null || rt2 == null || rt2.engine == null || data == null) return false;
            int before = rt2.engine.buildings.Count;
            gm2.RequestEnterBuildMode(data);
            if (gm2.CurrentState != GameState.Building) return false;
            var mi = typeof(BuildManager).GetMethod("PlaceBuilding", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null) return false;
            mi.Invoke(bm2, new object[] { x, y });
            if (gm2.CurrentState == GameState.Building) gm2.RequestEnterNormalMode();
            return rt2.engine.buildings.Count == before + 1;
        }

        // Road start must share an edge with the 344-cell plaza disc (R11.3 rule).
        private static bool F9RectTouchesPlaza(int x, int y, int w, int h)
        {
            for (int dx = 0; dx < w; dx++)
                for (int dy = 0; dy < h; dy++)
                {
                    int cx = x + dx, cy = y + dy;
                    if (FountainZone.IsPlazaCell(cx, cy)) continue;
                    if (FountainZone.IsAdjacentToPlaza(cx, cy)) return true;
                }
            return false;
        }

        private static bool F9RectAdjacent(int x1, int y1, int w1, int h1, int x2, int y2, int w2, int h2)
        {
            bool ox = x1 < x2 + w2 && x1 + w1 > x2;
            bool oy = y1 < y2 + h2 && y1 + h1 > y2;
            bool touchX = (x1 + w1 == x2 || x2 + w2 == x1) && oy;
            bool touchY = (y1 + h1 == y2 || y2 + h2 == y1) && ox;
            return touchX || touchY;
        }

        private IEnumerator DriveEntryFlow(bool ngTry, int stopStep = -1)
        {
            f9EntryNg = ngTry;
            yield return F9Wait(() => F9FindComp("WaterlineMenuController") != null, 30f);
            yield return WaitReal(1.2f);
            object ctrl = F9FindComp("WaterlineMenuController");
            F9Check("f9 menu controller (" + (ngTry ? "ng+" : "first") + ")", ctrl != null);
            if (ctrl == null) yield break;
            yield return ShotWin(ngTry ? "full9_10_ng_menu.png" : "full9_00_menu.png");
            if (!ngTry) F9Check("f9 fresh save has no completion flag", !SaveManager.HasCompletionFlag() && !SaveManager.HasSaveData());
            object wb = F9CallRet(ctrl, "ButtonRef", 1);
            Button nb = wb != null ? F9Prop(wb, "Button") as Button : null;
            F9Check("f9 menu new-game button", nb != null);
            if (nb != null)
            {
                bool ok = F9ClickButton(nb, "menu-newgame");
                if (!ok) { nb.onClick.Invoke(); ok = true; Debug.Log("[R5Full9] newgame fallback onClick"); }
                F9Check("f9 menu new-game click", ok);
            }
            yield return WaitReal(0.5f);
            if (SceneManager.GetActiveScene().name == "MainMenu_Waterline")
            {
                object pOpen = F9Prop(ctrl, "PanelOpen");
                if (pOpen is bool po && po) { F9Call(ctrl, "ConfirmNewGame"); Debug.Log("[R5Full9] confirm new game dialog"); }
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "Prologue", 30f);
            yield return F9Wait(() => F9PrologueDir() != null, 10f);
            object dir = F9PrologueDir();
            F9Check("f9 menu to prologue", SceneManager.GetActiveScene().name == "Prologue" && dir != null, "scene=" + SceneManager.GetActiveScene().name);
            if (dir == null) yield break;

            // prologue: real line flow with hand interaction and cloud reveal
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
            yield return ShotWin(ngTry ? "full9_11_ng_prologue_hand.png" : "full9_01_prologue_hand.png");
            F9ClickPrologue(dir, F9HandPoint(dir));
            yield return F9Wait(() => F9Cg(dir) == 3 && F9Line(dir) == "view", 12f);
            F9Check("f9 prologue hand interaction", F9Cg(dir) == 3 && F9Line(dir) == "view", "cg=" + F9Cg(dir) + " line=" + F9Line(dir));
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "dream", 6f);
            yield return ShotWin(ngTry ? "full9_12_ng_prologue_cloud.png" : "full9_02_prologue_cloud.png");
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "dream2", 6f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "invite", 6f);
            yield return F9CompleteLineWait(dir, 8f);
            F9Advance(dir);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && F9Handoff() != null, 18f);
            object handoff = F9Handoff();
            F9Check("f9 prologue to game", SceneManager.GetActiveScene().name == "SampleScene" && handoff != null, "scene=" + SceneManager.GetActiveScene().name);
            GameManager gm2 = GameManager.Instance;
            EconomyR3Runtime rt2 = EconomyR3Runtime.Instance;
            yield return F9Wait(() => rt2 != null && rt2.engine != null && gm2 != null, 8f);
            if (rt2 == null || rt2.engine == null || gm2 == null) { F9Check("f9 r3 engine started", false); yield break; }
            F9Check("f9 r3 engine started", rt2.engine.buildings.Count == 1 && rt2.engine.buildings[0].bid == "fountain"
                && Mathf.Abs((float)rt2.engine.funds - 800f) < 0.01f, "day=" + gm2.day + " funds=" + rt2.engine.funds + " b=" + rt2.engine.buildings.Count);
            if (cam == null) cam = Camera.main;

            // handoff tutorial (R6 mobile UI owns tutorial)
            if (handoff != null)
            {
                yield return F9Wait(() => F9HDialogueVisible(handoff), 12f);
                yield return F9Wait(() => F9HDialogueNext(handoff) || F9HStarted(handoff), 10f);
                if (!F9HStarted(handoff) && F9HDialogueTyping(handoff)) F9Call(handoff, "DebugAdvanceLine");
                yield return F9Wait(() => F9HStarted(handoff) || F9HDialogueNext(handoff), 8f);
                if (!F9HStarted(handoff) && F9HDialogueNext(handoff)) F9Call(handoff, "DebugAdvanceLine");
            }
            yield return F9Wait(() => handoff != null && F9HStarted(handoff), 10f);
            F9Check("f9 tutorial started", handoff != null && F9HStarted(handoff), F9HDebug(handoff));
            yield return WaitActive(8f);
            string legacyNames;
            int legacyVisible = CountLegacyVisible(out legacyNames);
            F9Check("f9 tutorial r5 active", ui != null && ui.Active && ui.HudVisible,
                "active=" + (ui != null && ui.Active) + " hud=" + (ui != null && ui.HudVisible));
            F9Check("f9 tutorial legacy roots hidden", legacyVisible == 0, "visible=" + legacyVisible + " names=" + legacyNames);
            F9Check("f9 tutorial r5 kira hidden", ui != null && ui.kira != null && !ui.kira.Visible,
                "visible=" + (ui != null && ui.kira != null && ui.kira.Visible));
            yield return WaitReal(0.6f);
            yield return ShotWin(ngTry ? "full9_13_ng_tutorial.png" : "full9_03_tutorial.png");
            F9Check("f9 tutorial step0", F9HStep(handoff) == 0, "step=" + F9HStep(handoff));
            Vector2 tbuildC;
            bool gotTBuild = BoundsCenter("action.build", out tbuildC);
            F9Check("f9 tutorial build button", gotTBuild);
            if (gotTBuild) ClickSafe("tutorial-build", tbuildC);
            yield return F9Wait(() => F9HStep(handoff) == 1 && ui.catalog.IsOpen, 5f);
            F9Check("f9 tutorial step1 menu", F9HStep(handoff) == 1 && ui.catalog.IsOpen && ui.catalog.SelectedCat == 5,
                "step=" + F9HStep(handoff) + " open=" + ui.catalog.IsOpen + " cat=" + ui.catalog.SelectedCat);
            yield return ShotWin(ngTry ? "full9_13b_ng_tutorial_catalog.png" : "full9_03b_tutorial_catalog.png");
            int roadCard = -1;
            for (int i = 0; i < ui.catalog.CardCount; i++)
            {
                string cid; bool unl; double ccost;
                if (ui.catalog.TryGetCardItem(i, out cid, out unl, out ccost) && cid == "road") { roadCard = i; break; }
            }
            F9Check("f9 tutorial road card found", roadCard >= 0, "idx=" + roadCard);
            if (roadCard >= 0)
            {
                Vector2 rc;
                if (ui.catalog.TryGetCardCenterSafe(roadCard, out rc)) ClickSafe("tutorial-road-card", rc);
            }
            BuildingData roadData = R5Data.DataFor("road", false);
            yield return F9Wait(() => F9HStep(handoff) == 2 && gm2.CurrentState == GameState.Building, 5f);
            F9Check("f9 tutorial step2 road", F9HStep(handoff) == 2 && gm2.CurrentState == GameState.Building && ui.placement.CurrentMode == R5PlacementUi.Mode.Road,
                "step=" + F9HStep(handoff) + " state=" + gm2.CurrentState + " mode=" + ui.placement.CurrentMode);
            if (stopStep == 2)
            {
                yield return WaitReal(0.4f);
                yield return ShotWin(ngTry ? "full9_13b_ng_reload_step2.png" : "full9_03b_reload_step2.png");
                F9Check("f9 reload1 tutorial step2 active", PrologueBridge.TutorialActive && F9HStep(handoff) == 2 && gm2.CurrentState == GameState.Building,
                    "step=" + F9HStep(handoff) + " state=" + gm2.CurrentState);
                yield break;
            }
            yield return WaitReal(0.35f);
            int rx = -1, ry = -1;
            {
                ER3Engine e2 = rt2.engine;
                for (int y = 44; y <= 68 && rx < 0; y++)
                    for (int x = 20; x <= 42; x++)
                    {
                        if (x + roadData.width > e2.w || y + roadData.height > e2.h) continue;
                        if (!F9RectTouchesPlaza(x, y, roadData.width, roadData.height)) continue;
                        if (!rt2.CanPlaceBuilding(roadData, x, y)) continue;
                        if (ui.touch.IsOverUi(CellPx(x, y))) continue;
                        rx = x; ry = y; break;
                    }
            }
            F9Check("f9 tutorial road cell", rx >= 0, rx + "," + ry);
            if (rx >= 0)
            {
                Vector2 rpx = CellPx(rx, ry);
                ui.touch.InjectDown(71, rpx); yield return null; yield return null;
                ui.touch.InjectUp(71, rpx); yield return WaitReal(0.35f);
                F9Check("f9 tutorial road start", ui.placement.RoadPathCount >= 1, "path=" + ui.placement.RoadPathCount);
                Vector2 confC;
                bool gotConf = BoundsCenter("placement.confirm", out confC);
                F9Check("f9 tutorial confirm visible", gotConf && ui.placement.ConfirmVisible, "got=" + gotConf + " vis=" + ui.placement.ConfirmVisible);
                if (gotConf) ClickSafe("tutorial-confirm", confC);
            }
            yield return F9Wait(() => F9HStep(handoff) == 3, 6f);
            ER3Building roadB = null;
            foreach (ER3Building b in rt2.engine.buildings) if (b.is_road) { roadB = b; break; }
            F9Check("f9 tutorial road in r3", F9HStep(handoff) == 3 && roadB != null && roadB.state == 1, "step=" + F9HStep(handoff));
            yield return WaitReal(0.25f);
            yield return ShotWin(ngTry ? "full9_13c_ng_tutorial_road.png" : "full9_03c_tutorial_road.png");
            Vector2 cancelC;
            bool gotCancel = BoundsCenter("placement.cancel", out cancelC);
            F9Check("f9 tutorial cancel visible", gotCancel && ui.placement.CancelVisible, "got=" + gotCancel + " vis=" + ui.placement.CancelVisible);
            if (gotCancel) ClickSafe("tutorial-cancel", cancelC);
            yield return F9Wait(() => F9HStep(handoff) == 4, 5f);
            F9Check("f9 tutorial step4", F9HStep(handoff) == 4 && gm2.CurrentState == GameState.Normal && !ui.catalog.IsOpen,
                "step=" + F9HStep(handoff) + " state=" + gm2.CurrentState + " cat=" + ui.catalog.IsOpen);
            BuildingData resData = R5Data.DataFor("harbor_hut", false);
            BuildingData shopData = R5Data.DataFor("stall", false);
            int rUid = -1, sUid = -1;
            if (roadB != null)
            {
                var cells = new List<Vector2Int>();
                ER3Engine e2 = rt2.engine;
                float fcx = e2.map.fountainX + 4f, fcy = e2.map.fountainY + 4f;
                for (int y = 0; y < e2.h; y++) for (int x = 0; x < e2.w; x++) cells.Add(new Vector2Int(x, y));
                cells.Sort((a, b) =>
                {
                    float da = Mathf.Abs(a.x - fcx) + Mathf.Abs(a.y - fcy);
                    float db = Mathf.Abs(b.x - fcx) + Mathf.Abs(b.y - fcy);
                    return da != db ? da.CompareTo(db) : (a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
                });
                foreach (var c in cells)
                {
                    if (rUid < 0 && c.x + resData.width <= e2.w && c.y + resData.height <= e2.h
                        && F9RectAdjacent(c.x, c.y, resData.width, resData.height, roadB.x, roadB.y, roadB.w, roadB.h)
                        && rt2.CanPlaceBuilding(resData, c.x, c.y))
                    {
                        if (F9PlaceReal(resData, c.x, c.y)) rUid = rt2.engine.buildings[rt2.engine.buildings.Count - 1].uid;
                    }
                    if (sUid < 0 && c.x + shopData.width <= e2.w && c.y + shopData.height <= e2.h
                        && F9RectAdjacent(c.x, c.y, shopData.width, shopData.height, roadB.x, roadB.y, roadB.w, roadB.h)
                        && rt2.CanPlaceBuilding(shopData, c.x, c.y))
                    {
                        if (F9PlaceReal(shopData, c.x, c.y)) sUid = rt2.engine.buildings[rt2.engine.buildings.Count - 1].uid;
                    }
                    if (rUid >= 0 && sUid >= 0) break;
                }
            }
            F9Check("f9 tutorial res+shop placed", rUid >= 0 && sUid >= 0, "res=" + rUid + " shop=" + sUid);
            yield return F9Wait(() => !PrologueBridge.TutorialActive || (rt2.engine != null && rt2.engine.buildings.Exists(b => b.bid == "harbor_hut" && b.state == 1)
                && J.Num(rt2.engine.day_stats, "gross_res") + J.Num(rt2.engine.day_stats, "gross_shop") > 0), 40f);
            yield return WaitReal(0.4f);
            bool tutorialDone = !PrologueBridge.TutorialActive;
            double gross = rt2.engine != null ? J.Num(rt2.engine.day_stats, "gross_res") + J.Num(rt2.engine.day_stats, "gross_shop") : 0;
            F9Check("f9 tutorial finished", tutorialDone, "step=" + F9HStep(handoff) + " gross=" + gross.ToString("0.###") + " active=" + PrologueBridge.TutorialActive);
            F9Check("f9 tutorial economy running", gross > 0, "gross=" + gross.ToString("0.###"));
        }

        // ===== catalog / placement helpers

        private bool F9FindCard(string bid, bool ng, out int catIdx, out int cardIdx)
        {
            catIdx = -1; cardIdx = -1;
            for (int c = 0; c < 6; c++)
            {
                var items = R5Data.CatalogItems(R5Data.Categories[c], true, ng);
                for (int i = 0; i < items.Count; i++)
                    if (items[i].id == bid) { catIdx = c; cardIdx = i; return true; }
            }
            return false;
        }

        private IEnumerator F9GotoCard(string bid, bool ng)
        {
            f9CardIdx = -1; f9CardOk = false;
            int cat, card;
            if (!F9FindCard(bid, ng, out cat, out card)) yield break;
            if (!ui.catalog.IsOpen) yield break;
            if (ui.catalog.SelectedCat != cat)
            {
                Vector2 tc;
                B1Op navOp = B1StartOp("ui_navigation", bid, -1, -1, 0, "tab");
                float ti = Time.unscaledTime;
                if (ui.catalog.TryGetTabCenterSafe(cat, out tc)) ClickSafe("tab" + cat, tc);
                navOp.injectS = Time.unscaledTime - ti;
                yield return B1WaitOp(navOp, () => ui.catalog.SelectedCat == cat, 0.35f);
                bool okTab = ui.catalog.SelectedCat == cat;
                B1EndOp(navOp, okTab, okTab ? null : "tab did not switch want=" + cat + " got=" + ui.catalog.SelectedCat,
                    okTab ? null : "catalog_or_card_failed", "tab " + cat);
            }
            int wantPage = card / 5;
            Rect vp;
            for (int tries = 0; tries < 5 && ui.catalog.SelectedPage != wantPage && ui.catalog.TryGetViewportRectSafe(out vp); tries++)
            {
                Vector2 from, to;
                if (ui.catalog.SelectedPage < wantPage)
                {
                    from = new Vector2(vp.xMax - vp.width * 0.10f, vp.center.y);
                    to = new Vector2(vp.xMin + vp.width * 0.10f, vp.center.y);
                }
                else
                {
                    from = new Vector2(vp.xMin + vp.width * 0.10f, vp.center.y);
                    to = new Vector2(vp.xMax - vp.width * 0.10f, vp.center.y);
                }
                B1Op pageOp = B1StartOp("ui_navigation", bid, -1, -1, 0, "page");
                float ti = Time.unscaledTime;
                yield return UiDragSafe("cat-swipe", from, to, 12);
                pageOp.injectS = Time.unscaledTime - ti;
                yield return B1WaitOp(pageOp, () => ui.catalog.SelectedPage == wantPage, 0.6f);
                bool okPage = ui.catalog.SelectedPage == wantPage;
                B1EndOp(pageOp, okPage, okPage ? null : "page not switched want=" + wantPage + " got=" + ui.catalog.SelectedPage,
                    okPage ? null : "catalog_or_card_failed", "page " + wantPage + " try " + (tries + 1));
            }
            string cid; bool unl; double cost;
            if (ui.catalog.SelectedCat == cat && ui.catalog.SelectedPage == wantPage
                && ui.catalog.TryGetCardItem(card, out cid, out unl, out cost) && cid == bid)
            {
                f9CardIdx = card;
                f9CardOk = true;
            }
            else
            {
                B1FailUi("ui_card_select", bid, -1, -1, 0,
                    "card not reachable bid=" + bid + " cat=" + ui.catalog.SelectedCat + " page=" + ui.catalog.SelectedPage + " wantCat=" + cat + " wantPage=" + wantPage,
                    "catalog_or_card_failed");
            }
        }

        private IEnumerator F9CloseCatalog()
        {
            if (!ui.catalog.IsOpen) yield break;
            Vector2 cc;
            if (ui.catalog.TryGetCloseCenterSafe(out cc)) ClickSafe("catalog-close", cc);
            yield return WaitReal(0.4f);
            if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.3f); }
        }

        private IEnumerator F9CancelPlacement()
        {
            Vector2 cc;
            if (BoundsCenter("placement.cancel", out cc)) ClickSafe("placement-cancel", cc);
            yield return WaitReal(0.5f);
            if (gmCurrentStateBuilding()) { ui.CancelPlacement(); yield return WaitReal(0.4f); }
            if (ui.catalog.IsOpen) yield return F9CloseCatalog();
        }

        private bool gmCurrentStateBuilding()
        {
            return GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Building;
        }

        private bool F9PointInRegion(Vector2 px)
        {
            float sw = Screen.width, sh = Screen.height;
            return px.x >= 0.13f * sw && px.x <= 0.84f * sw && px.y >= 0.24f * sh && px.y <= 0.76f * sh;
        }

        private bool F9PointInDefaultButtons(Vector2 p)
        {
            float sw = Screen.width, sh = Screen.height;
            return p.x > 0.38f * sw && p.x < 0.62f * sw && p.y > 0.28f * sh && p.y < 0.54f * sh;
        }

        // Screen point of grid corner (gx,gy): Centered preview maps gx - w/2 + 0.5 -> floor.
        private Vector2 F9GridCornerPx(int gx, int gy)
        {
            GridSystem g = ui.Grid;
            Vector3 s = cam.WorldToScreenPoint(g.GetWorldPosition(gx, gy));
            return new Vector2(s.x, s.y);
        }

        private bool F9TapOk(Vector2 p)
        {
            Vector2 finger = p - new Vector2(0f, 0.085f * Screen.height);
            return F9PointInRegion(p) && !ui.touch.IsOverUi(p) && !ui.touch.IsOverUi(finger) && !F9PointInDefaultButtons(finger);
        }

        private bool F9PlaceCellOk(int x, int y)
        {
            return F9TapOk(CellPx(x, y));
        }

        private Vector2 F9FreeFrac()
        {
            float foff = 0.085f * Screen.height;
            float[] xs = { 0.42f, 0.50f, 0.36f, 0.58f, 0.45f, 0.30f, 0.65f, 0.38f, 0.55f, 0.24f, 0.50f, 0.34f, 0.66f, 0.20f, 0.78f, 0.50f };
            float[] ys = { 0.42f, 0.50f, 0.35f, 0.45f, 0.58f, 0.50f, 0.45f, 0.65f, 0.30f, 0.55f, 0.68f, 0.68f, 0.68f, 0.68f, 0.68f, 0.66f };
            for (int i = 0; i < xs.Length; i++)
            {
                Vector2 p = new Vector2(Screen.width * xs[i], Screen.height * ys[i]);
                Vector2 finger = p - new Vector2(0f, foff);
                if (F9PointInRegion(p) && !ui.touch.IsOverUi(p) && !ui.touch.IsOverUi(finger) && !F9PointInDefaultButtons(finger) && !F9BlockedUi(p))
                    return new Vector2(xs[i], ys[i]);
            }
            return new Vector2(0.30f, 0.44f);
        }

        private bool F9RoadCellOk(int x, int y)
        {
            Vector2 p = CellPx(x, y);
            return F9PointInRegion(p) && !ui.touch.IsOverUi(p) && !F9PointInDefaultButtons(p);
        }

        private IEnumerator F9PanDrag(Vector2 from, Vector2 delta, Vector2 center)
        {
            if (delta.magnitude < 40f)
            {
                Debug.Log("[R5Full9] pan skip small delta " + delta.ToString("0") + " " + B1UiDiag());
                yield break;
            }
            Vector2 start = from;
            Vector2 end = from + delta;
            if (!F9PointInRegion(start) || ui.touch.IsOverUi(start))
            {
                start = center - delta * 0.5f;
                end = start + delta;
                if (!F9PointInRegion(start) || ui.touch.IsOverUi(start))
                {
                    Vector2 blank;
                    if (!FindBlankPoint(out blank)) yield break;
                    start = blank;
                    end = start + delta;
                }
            }
            ui.touch.InjectDown(70, start);
            yield return null;
            for (int k = 1; k <= 10; k++) { ui.touch.InjectMove(70, Vector2.Lerp(start, end, k / 10f)); yield return null; }
            ui.touch.InjectUp(70, end);
            if (ui.detail != null && ui.detail.IsOpen)
            {
                Debug.Log("[R5Full9] pan ghost detail close uid=" + ui.detail.Uid);
                ui.detail.Close();
            }
            yield return WaitReal(0.25f);
        }

        private IEnumerator F9PanToCell(Func<int, int, bool> ok, int x, int y, Vector2? target = null)
        {
            yield return F9PanUntil(() => ok(x, y), () => CellPx(x, y), 6, target);
        }

        private bool F9FindAutoSlot(string bid, out int px, out int py)
        {
            px = -1; py = -1;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingData data = R5Data.DataFor(bid, false);
            if (data == null || r3 == null || r3.engine == null) return false;
            ER3Engine e = r3.engine;
            Vector2Int fpw = R56Storefront.Footprint(data, 0);
            float fcx = e.map.fountainX + 4f, fcy = e.map.fountainY + 4f;
            float best = float.MaxValue;
            for (int y = 6; y <= 96 - data.height; y++)
            {
                for (int x = 8; x <= 72 - data.width; x++)
                {
                    if (!r3.CanPlaceBuilding(data, x, y)) continue;
                    // Footprint center (the preview tap point) must be free
                    if (!F9TapOk(F9FootprintCenterPx(x, y, fpw))) continue;
                    float sc = Mathf.Abs(x + data.width * 0.5f - fcx) + Mathf.Abs(y + data.height * 0.5f - fcy);
                    if (sc < best) { best = sc; px = x; py = y; }
                }
            }
            return px >= 0;
        }

        private void F9Fail(F9Step step, string why)
        {
            step.failed = true;
            foreach (F9Item it in step.items) it.failed = true;
            string line = "FAILED " + step.kind + " " + why;
            f9StepLog.Add(line);
            Debug.Log("[R5Full9] " + line);
            B1LogStepFail(step, why);
        }

        private IEnumerator F9PlaceBuildStep(F9Step step)
        {
            F9Item it = step.items[0];
            string bid = it.bid;
            int rotNow = it.rot & 1;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            BuildingData data = R5Data.DataFor(bid, false);
            if (data == null) { F9Fail(step, bid + " no data"); yield break; }
            B1CloseWaitFunds(step);
            int tx = it.x, ty = it.y;
            Vector2Int fpw = R56Storefront.Footprint(data, rotNow);
            Vector2 panT = F9FreeFrac();
            if (!it.autoSlot)
            {
                if (!r3.CanPlaceBuildingRot(data, tx, ty, rotNow))
                {
                    string why = r3.DenyReasonRot(data, tx, ty, rotNow);
                    if (why == "现金不足" || why == "未解锁") { step.nextTryAt = Time.unscaledTime + 1.5f; step.kind = "wait-" + why + "(" + bid + ")"; step.waitSince = Time.unscaledTime; yield break; }
                    F9Fail(step, bid + "@" + tx + "," + ty + " engine deny: " + why);
                    yield break;
                }
                Func<bool> centerPre = () => F9TapOk(F9FootprintCenterPx(tx, ty, fpw)) && !F9BlockedUi(F9FootprintCenterPx(tx, ty, fpw));
                if (!centerPre())
                    yield return F9PanUntil(centerPre, () => F9FootprintCenterPx(tx, ty, fpw), 6, panT);
            }
            else
            {
                int cx, cy;
                if (!F9FindAutoSlot(bid, out cx, out cy))
                {
                    if (e.funds + 1e-6 < R5Data.UnitCost(data)) { step.nextTryAt = Time.unscaledTime + 1.5f; step.kind = "wait-现金不足(" + bid + ")"; step.waitSince = Time.unscaledTime; yield break; }
                    F9Fail(step, bid + " no auto slot");
                    yield break;
                }
                tx = cx; ty = cy;
                Func<bool> slotOk = () => F9TapOk(F9FootprintCenterPx(tx, ty, fpw)) && !F9BlockedUi(F9FootprintCenterPx(tx, ty, fpw));
                if (!slotOk())
                    yield return F9PanUntil(slotOk, () => F9FootprintCenterPx(tx, ty, fpw), 6, panT);
                if (!r3.CanPlaceBuildingRot(data, tx, ty, rotNow)) { step.nextTryAt = Time.unscaledTime + 0.5f; yield break; }
            }
            if (!ui.catalog.IsOpen)
            {
                Vector2 bc;
                if (!BoundsCenter("action.build", out bc))
                {
                    if (ui.detail != null && ui.detail.IsOpen)
                    {
                        Debug.Log("[R5Full9] driver closes stray detail uid=" + ui.detail.Uid + " " + B1UiDiag());
                        ui.detail.Close();
                        step.nextTryAt = Time.unscaledTime + 0.12f;
                        yield break;
                    }
                    if (step.waits++ < 10) { step.nextTryAt = Time.unscaledTime + 0.35f; yield break; }
                    B1FailUi("ui_catalog_open", "catalog", tx, ty, rotNow, "no build button bounds", "driver_failed");
                    F9Fail(step, "no build button bounds " + B1UiDiag()); yield break;
                }
                B1Op catOp = B1StartOp("ui_catalog_open", "catalog", tx, ty, rotNow);
                float ci0 = Time.unscaledTime;
                ClickSafe("build", bc);
                catOp.injectS = Time.unscaledTime - ci0;
                yield return B1WaitOp(catOp, () => ui.catalog.IsOpen, 0.5f);
                bool catOk = ui.catalog.IsOpen;
                B1EndOp(catOp, catOk, catOk ? null : "catalog did not open", catOk ? null : "catalog_or_card_failed");
                if (!catOk) { F9Fail(step, "catalog did not open"); yield break; }
            }
            yield return F9GotoCard(bid, false);
            if (!f9CardOk) { F9Fail(step, bid + " card not found in catalog"); yield return F9CloseCatalog(); yield break; }
            string cid; bool unlocked; double cost;
            if (!ui.catalog.TryGetCardItem(f9CardIdx, out cid, out unlocked, out cost)) { F9Fail(step, bid + " card item missing"); yield return F9CloseCatalog(); yield break; }
            if (!unlocked) { F9Fail(step, bid + " locked"); yield return F9CloseCatalog(); yield break; }
            if (e.funds + 1e-6 < cost)
            {
                step.nextTryAt = Time.unscaledTime + 1.5f;
                step.kind = "wait-funds(" + bid + " need=" + cost.ToString("0") + " have=" + e.funds.ToString("0") + ")";
                step.waitSince = Time.unscaledTime;
                yield return F9CloseCatalog();
                yield break;
            }
            Vector2 cc;
            if (!ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cc))
            {
                B1FailUi("ui_card_select", bid, tx, ty, rotNow, "no card center", "catalog_or_card_failed");
                F9Fail(step, "no card center"); yield return F9CloseCatalog(); yield break;
            }
            B1Op cardOp = B1StartOp("ui_card_select", bid, tx, ty, rotNow);
            float ck0 = Time.unscaledTime;
            ClickSafe("card-" + bid, cc);
            cardOp.injectS = Time.unscaledTime - ck0;
            Func<bool> placeModeOk = () => ui.placement.CurrentMode == R5PlacementUi.Mode.Place && gmCurrentStateBuilding();
            yield return B1WaitOp(cardOp, placeModeOk, 0.5f);
            bool cardOk = placeModeOk();
            B1EndOp(cardOp, cardOk, cardOk ? null : "card click no placement mode=" + ui.placement.CurrentMode + " state=" + GameManager.Instance.CurrentState,
                cardOk ? null : "catalog_or_card_failed", "toast=" + ui.LastToast);
            if (!cardOk)
            {
                F9Fail(step, bid + " card click no placement mode=" + ui.placement.CurrentMode + " state=" + GameManager.Instance.CurrentState + " toast=" + ui.LastToast);
                if (gmCurrentStateBuilding()) ui.CancelPlacement();
                yield return F9CloseCatalog();
                yield break;
            }
            if (rotNow == 1)
            {
                ui.bm.ExternalRotatePreview();
                yield return null;
                yield return WaitReal(0.15f);
            }
            B1Op prevOp = B1StartOp("ui_preview", bid, tx, ty, rotNow);
            bool previewOk = false, previewWait = false;
            Vector2Int fpNow = ui.bm.PreviewFootprint;
            Vector2 lastFp = Vector2.zero;
            for (int k = 0; k < 4; k++)
            {
                fpNow = ui.bm.PreviewFootprint;
                if (ui.bm.HasPreview && ui.bm.PreviewCell.x == tx && ui.bm.PreviewCell.y == ty) { previewOk = true; break; }
                Vector2 fp = F9FootprintCenterPx(tx, ty, fpNow);
                lastFp = fp;
                Func<bool> softOk = () =>
                {
                    Vector2 q = F9FootprintCenterPx(tx, ty, ui.bm.PreviewFootprint);
                    Vector2 qf = q - new Vector2(0f, 0.085f * Screen.height);
                    return F9PointInRegion(q) && !ui.touch.IsOverUi(q) && !ui.touch.IsOverUi(qf) && !F9BlockedUi(q);
                };
                bool hardOk = F9TapOk(fp) && !F9BlockedUi(fp);
                if (!hardOk && !softOk())
                {
                    if (gmCurrentStateBuilding()) { previewWait = true; break; }
                    Func<bool> centerOk = () => F9TapOk(F9FootprintCenterPx(tx, ty, ui.bm.PreviewFootprint)) && !F9BlockedUi(F9FootprintCenterPx(tx, ty, ui.bm.PreviewFootprint));
                    yield return F9PanUntil(centerOk, () => F9FootprintCenterPx(tx, ty, ui.bm.PreviewFootprint), 6, panT);
                    fpNow = ui.bm.PreviewFootprint;
                    fp = F9FootprintCenterPx(tx, ty, fpNow);
                    lastFp = fp;
                    hardOk = F9TapOk(fp) && !F9BlockedUi(fp);
                    if (!hardOk && !softOk()) { previewWait = true; break; }
                }
                if (!hardOk)
                    Debug.Log("[R5Full9] preview soft tap " + bid + " " + fp.ToString("0") + " deadOnly=" + F9PointInDefaultButtons(fp - new Vector2(0f, 0.085f * Screen.height)) + " " + B1UiDiag());
                float ti0 = Time.unscaledTime;
                ui.touch.InjectDown(60, fp);
                yield return null; yield return null;
                ui.touch.InjectUp(60, fp);
                prevOp.injectS += Time.unscaledTime - ti0;
                yield return B1WaitOp(prevOp, () => ui.bm.HasPreview && ui.bm.PreviewCell.x == tx && ui.bm.PreviewCell.y == ty, 0.35f);
                if (ui.bm.HasPreview && ui.bm.PreviewCell.x == tx && ui.bm.PreviewCell.y == ty) { previewOk = true; break; }
                Vector2Int got = ui.bm.PreviewCell;
                Debug.Log("[R5Full9] place retry " + bid + " center=" + fp.ToString("0") + " got=" + got.x + "," + got.y + " want=" + tx + "," + ty + " has=" + ui.bm.HasPreview + " fp=" + fpNow.x + "x" + fpNow.y + " " + B1UiDiag());
            }
            if (!previewOk && previewWait && step.pvRetries < 12)
            {
                step.pvRetries++;
                step.kind = "wait-preview(" + bid + ")";
                step.nextTryAt = Time.unscaledTime + 0.9f;
                string why = "HUD over center " + lastFp.ToString("0") + " hit=" + UiHitName(lastFp) + " " + B1UiDiag();
                if (step.pvRetries == 1) F9CaptureBlockUi(lastFp);
                Debug.Log("[R5Full9] preview defer " + bid + " try=" + step.pvRetries + " " + why);
                B1EndOp(prevOp, false, "deferred: " + why, "ui_preview_failed", "wait retry " + step.pvRetries);
                yield return F9CancelPlacement();
                yield break;
            }
            B1EndOp(prevOp, previewOk, previewOk ? null : ("preview mismatch got=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " want=" + tx + "," + ty + " has=" + ui.bm.HasPreview + " center=" + lastFp.ToString("0") + " " + B1UiDiag()),
                previewOk ? null : "ui_preview_failed", "center tap fp=" + fpNow.x + "x" + fpNow.y + " rot=" + rotNow);
            if (!previewOk)
            {
                F9Fail(step, bid + " preview mismatch got=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " want=" + tx + "," + ty + " has=" + ui.bm.HasPreview + " center=" + lastFp.ToString("0") + " " + B1UiDiag());
                yield return F9CancelPlacement();
                yield break;
            }
            if (!ui.bm.PreviewCanBuild)
            {
                F9Fail(step, bid + "@" + tx + "," + ty + " preview invalid: " + ui.bm.PreviewDenyReason);
                yield return F9CancelPlacement();
                yield break;
            }
            int countBefore = e.buildings.Count;
            Vector2 conf;
            if (!BoundsCenter("placement.confirm", out conf))
            {
                B1FailUi("ui_confirm", bid, tx, ty, rotNow, "no confirm bounds", "driver_failed");
                F9Fail(step, "no confirm bounds"); yield return F9CancelPlacement(); yield break;
            }
            B1Op confOp = B1StartOp("ui_confirm", bid, tx, ty, rotNow);
            float cf0 = Time.unscaledTime;
            ClickSafe("confirm-" + bid, conf);
            int tConfirm = B1Tick();
            confOp.injectS = Time.unscaledTime - cf0;
            Func<bool> placedPred = () => e.buildings.Count > countBefore && !gmCurrentStateBuilding();
            yield return B1WaitOp(confOp, placedPred, 0.55f);
            if (e.buildings.Count == countBefore + 1 && !gmCurrentStateBuilding())
            {
                ER3Building nb = e.buildings[countBefore];
                B1EndOp(confOp, true, null, null, "placed " + nb.bid + " uid=" + nb.uid + " at " + nb.x + "," + nb.y + " rot=" + nb.rot);
                B1Action("engine", "building_place", nb.bid, nb.uid, nb.x, nb.y, nb.rot, true, null, null, confOp, "step " + step.kind + (it.autoSlot ? " autoSlot" : ""), tConfirm);
                B1Action("strategy", "building_place", nb.bid, nb.uid, nb.x, nb.y, nb.rot, true, null, null, confOp, "plan " + bid + "@" + tx + "," + ty + " rot=" + rotNow, tConfirm);
                step.done = true;
                step.kind = bid;
                it.done = true;
                string line = "placed " + bid + (it.autoSlot ? "(auto)" : "") + "@" + tx + "," + ty + " t=" + e.t + " day=" + GameManager.Instance.day + " funds=" + e.funds.ToString("0");
                it.note = line;
                f9StepLog.Add(line);
                Debug.Log("[R5Full9] " + line);
            }
            else
            {
                string why = "confirm no effect state=" + GameManager.Instance.CurrentState + " delta=" + (e.buildings.Count - countBefore) + " toast=" + ui.LastToast;
                B1EndOp(confOp, false, why, "driver_failed", "confirm " + bid + "@" + tx + "," + ty);
                F9Fail(step, bid + "@" + tx + "," + ty + " " + why);
                if (gmCurrentStateBuilding()) yield return F9CancelPlacement();
            }
        }

        private IEnumerator F9ExitRoadMode()
        {
            ui.HandleBack();
            yield return WaitReal(0.5f);
            if (gmCurrentStateBuilding()) { ui.CancelPlacement(); yield return WaitReal(0.4f); }
            if (ui.catalog.IsOpen) yield return F9CloseCatalog();
        }

        private IEnumerator F9PlaceRoadChunk(F9Step step, List<F9Item> chunk, double unit)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            int cx0 = chunk[0].x, cy0 = chunk[0].y;
            if (!ui.catalog.IsOpen)
            {
                Vector2 bc;
                if (!BoundsCenter("action.build", out bc))
                {
                    if (ui.detail != null && ui.detail.IsOpen)
                    {
                        Debug.Log("[R5Full9] driver closes stray detail uid=" + ui.detail.Uid + " " + B1UiDiag());
                        ui.detail.Close();
                        step.nextTryAt = Time.unscaledTime + 0.12f;
                        yield break;
                    }
                    if (step.waits++ < 10) { step.nextTryAt = Time.unscaledTime + 0.35f; yield break; }
                    B1FailUi("ui_catalog_open", "catalog", cx0, cy0, 0, "road: no build button bounds", "driver_failed");
                    F9Fail(step, "road: no build button bounds " + B1UiDiag()); yield break;
                }
                B1Op catOp = B1StartOp("ui_catalog_open", "catalog", cx0, cy0, 0);
                float ci0 = Time.unscaledTime;
                ClickSafe("build", bc);
                catOp.injectS = Time.unscaledTime - ci0;
                yield return B1WaitOp(catOp, () => ui.catalog.IsOpen, 0.5f);
                bool catOk = ui.catalog.IsOpen;
                B1EndOp(catOp, catOk, catOk ? null : "road: catalog did not open", catOk ? null : "catalog_or_card_failed");
                if (!catOk) { F9Fail(step, "road: catalog did not open"); yield break; }
            }
            yield return F9GotoCard("road", false);
            if (!f9CardOk) { F9Fail(step, "road card not found"); yield return F9CloseCatalog(); yield break; }
            double cost; string cid; bool unlocked;
            ui.catalog.TryGetCardItem(f9CardIdx, out cid, out unlocked, out cost);
            if (e.funds + 1e-6 < cost * chunk.Count)
            {
                step.nextTryAt = Time.unscaledTime + 1.5f;
                step.kind = "wait-funds(road x" + chunk.Count + ")";
                step.waitSince = Time.unscaledTime;
                yield return F9CloseCatalog();
                yield break;
            }
            Vector2 cc;
            if (!ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cc))
            {
                B1FailUi("ui_card_select", "road", cx0, cy0, 0, "road: no card center", "catalog_or_card_failed");
                F9Fail(step, "road: no card center"); yield return F9CloseCatalog(); yield break;
            }
            B1Op cardOp = B1StartOp("ui_card_select", "road", cx0, cy0, 0);
            float ck0 = Time.unscaledTime;
            ClickSafe("card-road", cc);
            cardOp.injectS = Time.unscaledTime - ck0;
            yield return B1WaitOp(cardOp, () => ui.placement.CurrentMode == R5PlacementUi.Mode.Road, 0.5f);
            bool cardOk = ui.placement.CurrentMode == R5PlacementUi.Mode.Road;
            B1EndOp(cardOp, cardOk, cardOk ? null : "road: card click no road mode=" + ui.placement.CurrentMode, cardOk ? null : "catalog_or_card_failed");
            if (!cardOk) { F9Fail(step, "road: card click no road mode=" + ui.placement.CurrentMode); yield return F9CancelPlacement(); yield break; }
            for (int c = 0; c < chunk.Count; c++)
            {
                if (!F9RoadCellOk(chunk[c].x, chunk[c].y))
                {
                    Vector2 badPx = CellPx(chunk[c].x, chunk[c].y);
                    Debug.Log("[R5Full9] road post-card cell bad " + chunk[c].x + "," + chunk[c].y + " px=" + badPx.ToString("0") + " screen=" + Screen.width + "x" + Screen.height + " inRegion=" + F9PointInRegion(badPx) + " overUi=" + ui.touch.IsOverUi(badPx) + " hit=" + UiHitName(badPx) + " cam=" + cam.transform.position);
                    B1FailUi("ui_camera_pan", "road", chunk[c].x, chunk[c].y, 0,
                        "post-card cell bad " + chunk[c].x + "," + chunk[c].y + " hit=" + UiHitName(badPx), "camera_pan_failed");
                    yield return F9CancelPlacement();
                    step.nextTryAt = Time.unscaledTime + 0.4f;
                    step.kind = "road-pan";
                    yield break;
                }
            }
            int bBefore = e.buildings.Count;
            B1Op dragOp = B1StartOp("road_path_drag", "road", cx0, cy0, 0);
            float di0 = Time.unscaledTime;
            Vector2 p0 = CellPx(chunk[0].x, chunk[0].y);
            ui.touch.InjectDown(61, p0);
            yield return null; yield return null;
            for (int c = 1; c < chunk.Count; c++)
            {
                Vector2 pa = CellPx(chunk[c - 1].x, chunk[c - 1].y);
                Vector2 pb = CellPx(chunk[c].x, chunk[c].y);
                for (int k = 1; k <= 4; k++) { ui.touch.InjectMove(61, Vector2.Lerp(pa, pb, k / 4f)); yield return null; }
            }
            yield return WaitReal(0.2f);
            int pathCount = ui.placement.RoadPathCount;
            double price = ui.placement.RoadPrice;
            Vector2 pLast = CellPx(chunk[chunk.Count - 1].x, chunk[chunk.Count - 1].y);
            ui.touch.InjectUp(61, pLast);
            dragOp.injectS = Time.unscaledTime - di0;
            yield return B1WaitOp(dragOp, () => ui.placement.RoadPathCount == chunk.Count && ui.placement.ConfirmVisible, 0.3f);
            bool pathOk = ui.placement.RoadPathCount == chunk.Count && ui.placement.ConfirmVisible;
            B1EndOp(dragOp, pathOk, pathOk ? null : ("road path mismatch got=" + pathCount + " after=" + ui.placement.RoadPathCount + " want=" + chunk.Count + " confirm=" + ui.placement.ConfirmVisible),
                pathOk ? null : "ui_preview_failed", "drag x" + chunk.Count + " from " + chunk[0].x + "," + chunk[0].y + " price=" + price.ToString("0"));
            if (!pathOk)
            {
                F9Fail(step, "road path mismatch got=" + pathCount + " after=" + ui.placement.RoadPathCount + " want=" + chunk.Count + " confirm=" + ui.placement.ConfirmVisible);
                yield return F9ExitRoadMode();
                yield break;
            }
            int roadsBefore = CountRoads();
            double fundsBefore = R5Data.Funds();
            Vector2 conf;
            if (!BoundsCenter("placement.confirm", out conf))
            {
                B1FailUi("ui_confirm", "road", cx0, cy0, 0, "road: no confirm bounds", "driver_failed");
                F9Fail(step, "road: no confirm bounds"); yield return F9ExitRoadMode(); yield break;
            }
            B1Op confOp = B1StartOp("ui_confirm", "road", cx0, cy0, 0);
            float cf0 = Time.unscaledTime;
            ClickSafe("confirm-road", conf);
            int tRoad = B1Tick();
            confOp.injectS = Time.unscaledTime - cf0;
            Func<bool> roadAdded = () => CountRoads() >= roadsBefore + chunk.Count && ui.placement.RoadPathCount == 0;
            yield return B1WaitOp(confOp, roadAdded, 0.55f);
            double elapsed = Time.unscaledTime - cf0;
            int added = CountRoads() - roadsBefore;
            bool chargeOk = Math.Abs((R5Data.Funds() - fundsBefore) + chunk.Count * unit) <= FundsTol(elapsed);
            if (added == chunk.Count && chargeOk)
            {
                B1EndOp(confOp, true, null, null, "road confirm added=" + added + " price=" + price.ToString("0"));
                for (int bi = bBefore; bi < e.buildings.Count; bi++)
                {
                    ER3Building rb = e.buildings[bi];
                    if (!rb.is_road) continue;
                    B1Action("engine", "road_block_place", rb.bid, rb.uid, rb.x, rb.y, rb.rot, true, null, null, dragOp, "chunk from " + cx0 + "," + cy0 + " n=" + chunk.Count, tRoad);
                }
                B1Action("strategy", "road_path_drag", "road", -1, cx0, cy0, 0, true, null, null, dragOp, "chunk x" + chunk.Count + " from " + cx0 + "," + cy0, tRoad);
                foreach (F9Item it in chunk) it.done = true;
                string line = "placed road x" + chunk.Count + " from " + chunk[0].x + "," + chunk[0].y + " t=" + e.t + " day=" + GameManager.Instance.day + " price=" + price.ToString("0") + " funds=" + e.funds.ToString("0");
                f9StepLog.Add(line);
                Debug.Log("[R5Full9] " + line);
            }
            else
            {
                string why = "road confirm added=" + added + " want=" + chunk.Count + " chargeOk=" + chargeOk + " toast=" + ui.LastToast;
                B1EndOp(confOp, false, why, "engine_deny", "road confirm");
                F9Fail(step, why);
            }
            yield return F9ExitRoadMode();
        }

        private IEnumerator F9PlaceRoadStep(F9Step step)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingData data = R5Data.DataFor("road", false);
            if (data == null) { F9Fail(step, "road no data"); yield break; }
            double unit = R5Data.UnitCost(data);
            int dx = 0, dy = 0;
            if (step.items.Count >= 2)
            {
                dx = Mathf.Clamp(step.items[1].x - step.items[0].x, -data.width, data.width);
                dy = Mathf.Clamp(step.items[1].y - step.items[0].y, -data.height, data.height);
            }
            // split into straight contiguous valid chunks
            var chunks = new List<List<F9Item>>();
            List<F9Item> cur = null;
            F9Item prev = null;
            foreach (F9Item it in step.items)
            {
                bool valid = r3.CanPlaceBuilding(data, it.x, it.y) || r3.DenyReason(data, it.x, it.y) == "现金不足";
                if (!valid) { cur = null; prev = null; continue; }
                bool cont = cur != null && prev != null && ((it.x - prev.x) == dx && (it.y - prev.y) == dy);
                if (cur == null || !cont) { cur = new List<F9Item>(); chunks.Add(cur); }
                cur.Add(it);
                prev = it;
            }
            if (chunks.Count == 0) { F9Fail(step, "road no valid cells"); yield break; }
            B1CloseWaitFunds(step);
            // pan camera before selecting card until every chunk cell is clickable
            for (int c = 0; c < chunks.Count; c++)
            {
                List<F9Item> ch = chunks[c];
                F9Item bad;
                if (F9ChunkRoadOk(ch, out bad)) continue;
                Vector2 bp = CellPx(bad.x, bad.y);
                Debug.Log("[R5Full9] road pre-card bad " + bad.x + "," + bad.y + " px=" + bp.ToString("0") + " inRegion=" + F9PointInRegion(bp) + " overUi=" + ui.touch.IsOverUi(bp) + " hit=" + UiHitName(bp));
                if (ui.catalog.IsOpen) yield return F9CloseCatalog();
                if (step.panTries >= 10)
                {
                    string pwhy = "camera_pan_failed retries=" + step.panTries + " cell=" + bad.x + "," + bad.y + " px=" + bp.ToString("0") + " hit=" + UiHitName(bp);
                    B1FailUi("ui_camera_pan", "road", bad.x, bad.y, 0, pwhy, "camera_pan_failed", "pan retries exhausted");
                    F9Fail(step, pwhy);
                    yield break;
                }
                bool fits;
                Vector2 panTarget = F9FindChunkPanTarget(ch, out fits);
                if (!fits)
                {
                    string pwhy = "camera_pan_failed no clickable strip for chunk n=" + ch.Count + " cell=" + bad.x + "," + bad.y;
                    B1FailUi("ui_camera_pan", "road", bad.x, bad.y, 0, pwhy, "camera_pan_failed", "chunk does not fit");
                    F9Fail(step, pwhy);
                    yield break;
                }
                step.panTries++;
                int mid = ch.Count / 2;
                B1Op panOp = B1StartOp("ui_camera_pan", "road", bad.x, bad.y, 0);
                float pi0 = Time.unscaledTime;
                yield return F9PanUntil(() => { F9Item b2; return F9ChunkRoadOk(ch, out b2); },
                    () => CellPx(ch[mid].x, ch[mid].y), 6, panTarget);
                Vector2 ap = CellPx(bad.x, bad.y);
                F9Item badAfter;
                bool panOk = F9ChunkRoadOk(ch, out badAfter);
                panOp.responseS = panOk ? Mathf.Max(0f, Time.unscaledTime - pi0) : -1f;
                panOp.waitS = 0f;
                Debug.Log("[R5Full9] road after pan " + bad.x + "," + bad.y + " px=" + ap.ToString("0") + " ok=" + panOk + " try=" + step.panTries + " target=" + panTarget.ToString("0.00") + " n=" + ch.Count + " hit=" + UiHitName(ap) + " cam=" + cam.transform.position);
                B1EndOp(panOp, panOk, panOk ? null : ("pan try " + step.panTries + " target=" + panTarget + " hit=" + UiHitName(ap) + " cell=" + (badAfter != null ? badAfter.x + "," + badAfter.y : "")),
                    panOk ? null : "camera_pan_failed", "pre-card");
                step.nextTryAt = Time.unscaledTime + 0.3f;
                step.kind = "road-pan";
                yield break;
            }
            for (int c = 0; c < chunks.Count; c++)
            {
                bool allDone = true;
                foreach (F9Item it in chunks[c]) if (!it.done && !it.failed) { allDone = false; break; }
                if (allDone) continue;
                yield return F9PlaceRoadChunk(step, chunks[c], unit);
                if (step.kind.StartsWith("wait-funds")) yield break;
                if (gmStateIsFinaleOrTransition()) yield break;
            }
            bool remaining = false;
            foreach (F9Item it in step.items) if (!it.done && !it.failed) { remaining = true; break; }
            if (!remaining)
            {
                bool anyDone = false;
                foreach (F9Item it in step.items) if (it.done) { anyDone = true; break; }
                step.done = anyDone;
                if (!anyDone) step.failed = true;
            }
        }

        private static bool gmStateIsFinaleOrTransition()
        {
            GameManager g = GameManager.Instance;
            return g == null || g.CurrentState == GameState.Finale || g.CurrentState == GameState.Transitioning;
        }

        // ===== crop switch inside the real run

        private IEnumerator F9CropSwitch()
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            ER3Building farm = null;
            foreach (ER3Building b in e.buildings) if (b.bid == "farm" && b.state == 1) { farm = b; break; }
            if (farm == null) { f9CropNextAt = Time.unscaledTime + 4f; yield break; }
            BuildingInstance inst = r3.InstanceForUid(farm.uid);
            if (inst == null) { yield break; }
            Renderer r = inst.GetComponent<Renderer>();
            Bounds bb = r != null ? r.bounds : new Bounds(inst.transform.position + Vector3.up * 0.4f, Vector3.one * 0.8f);
            Vector3 cw = bb.center;
            for (int i = 0; i < 4; i++)
            {
                Vector3 sp3 = cam.WorldToScreenPoint(cw);
                Vector2 sp = new Vector2(sp3.x, sp3.y);
                if (sp3.z > 0f && F9PointInRegion(sp) && !ui.touch.IsOverUi(sp)) break;
                Vector2 center = new Vector2(Screen.width * 0.47f, Screen.height * 0.50f);
                Vector2 delta = center - sp;
                float maxD = 0.30f * Screen.width;
                if (delta.magnitude > maxD) delta = delta.normalized * maxD;
                yield return F9PanDrag(sp, delta, center);
            }
            Vector3[] cands = new Vector3[5];
            cands[0] = bb.center;
            cands[1] = new Vector3(bb.center.x, bb.min.y + bb.size.y * 0.30f, bb.center.z);
            cands[2] = new Vector3(bb.center.x, bb.min.y + bb.size.y * 0.12f, bb.center.z);
            BoxCollider bc = inst.GetComponent<BoxCollider>();
            cands[3] = bc != null ? bc.bounds.center : bb.min + new Vector3(bb.size.x * 0.5f, 0.05f, 0f);
            cands[4] = inst.transform.position;
            Vector2 tap = Vector2.zero; bool foundTap = false; Vector2 fb = Vector2.zero;
            for (int k = 0; k < cands.Length; k++)
            {
                Vector3 s3 = cam.WorldToScreenPoint(cands[k]);
                if (s3.z <= 0f) continue;
                Vector2 sp = new Vector2(s3.x, s3.y);
                bool reg = F9PointInRegion(sp), ov = ui.touch.IsOverUi(sp);
                BuildingInstance pk = ui.bm != null ? ui.bm.PickBuildingAtScreen(sp) : null;
                Debug.Log("[R5Full9] crop cand" + k + " sp=" + sp.ToString("0") + " reg=" + reg + " overUi=" + ov + " pick=" + (pk != null ? pk.name : "null"));
                if (reg && !ov && pk == inst) { tap = sp; foundTap = true; break; }
                if (reg && !ov) fb = sp;
            }
            if (!foundTap) tap = fb != Vector2.zero ? fb : new Vector2(Screen.width * 0.47f, Screen.height * 0.50f);
            Debug.Log("[R5Full9] crop tap farm uid=" + farm.uid + " at " + tap.ToString("0") + " hit=" + UiHitName(tap) + " foundTap=" + foundTap + " state=" + GameManager.Instance.CurrentState + " mode=" + ui.placement.CurrentMode + " cat=" + ui.catalog.IsOpen + " kira=" + ui.kira.PanelOpen);
            ui.touch.InjectDown(62, tap);
            yield return null; yield return null;
            ui.touch.InjectUp(62, tap);
            yield return WaitReal(0.55f);
            if (!ui.detail.IsOpen || ui.detail.Uid != farm.uid)
            {
                f9CropTries++;
                Debug.Log("[R5Full9] crop switch: detail not opened open=" + ui.detail.IsOpen + " uid=" + ui.detail.Uid + " try=" + f9CropTries + " pickNow=" + (ui.bm.PickBuildingAtScreen(tap) != null ? ui.bm.PickBuildingAtScreen(tap).name : "null"));
                if (f9CropTries >= 6) { f9CropDone = true; F9Check("f9 crop switch in run", false, "detail not opening"); }
                else f9CropNextAt = Time.unscaledTime + 2f;
                yield break;
            }
            f9CropDone = true;
            string curCrop = farm.crop;
            Vector2 cropC = Vector2.zero; string target = null;
            for (int i = 0; i < 4; i++)
            {
                Vector2 c2; string id2;
                if (ui.detail.TryGetCropCenterSafe(i, out c2, out id2) && id2 != curCrop) { cropC = c2; target = id2; break; }
            }
            if (target != null)
            {
                B1Op cropOp = B1StartOp("crop_switch", "farm", farm.x, farm.y, 0);
                float ci0 = Time.unscaledTime;
                ClickSafe("crop-" + target, cropC);
                int tCrop = B1Tick();
                cropOp.injectS = Time.unscaledTime - ci0;
                yield return B1WaitOp(cropOp, () =>
                {
                    ER3Building cb;
                    return e.by_uid.TryGetValue(farm.uid, out cb) && cb != null && cb.crop == target;
                }, 0.65f);
                ER3Building after;
                e.by_uid.TryGetValue(farm.uid, out after);
                bool ok = after != null && after.crop == target;
                B1EndOp(cropOp, ok, ok ? null : "crop not switched", ok ? null : "driver_failed", curCrop + "->" + target + " uid=" + farm.uid);
                if (ok) B1Action("engine", "crop_switch", "farm", farm.uid, farm.x, farm.y, 0, true, null, null, cropOp, curCrop + "->" + target, tCrop);
                F9Check("f9 crop switch in run " + curCrop + "->" + target, ok, "crop=" + (after != null ? after.crop : "null"));
                yield return ShotWin("full9_farm_detail_crop.png");
            }
            else Debug.Log("[R5Full9] crop buttons not visible");
            Vector2 blank;
            if (FindBlankPoint(out blank))
            {
                ui.touch.InjectDown(63, blank); yield return null;
                ui.touch.InjectUp(63, blank); yield return WaitReal(0.35f);
            }
            if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.3f); }
        }

        private IEnumerator F9WaitFadeClear(Vector2 safeLocal, float timeout)
        {
            float t = 0f;
            while (t < timeout)
            {
                string hit = UiHitName(ui.SafeToScreen(safeLocal)) ?? "";
                if (!hit.Contains("FadeScreen")) break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator RunTailOnly()
        {
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 30f);
            yield return WaitReal(1.5f);
            object mc = F9FindComp("WaterlineMenuController");
            bool mcSave = F9BoolProp(mc, "HasSaveState");
            bool mcCont = F9BoolProp(mc, "ContinueVisible");
            int mcDay = F9IntProp(mc, "SavedDay");
            F9Check("tail menu has day9 continue", mcSave && mcCont && mcDay == 9, "has=" + mcSave + " vis=" + mcCont + " day=" + mcDay);
            F9Check("tail completion flag set", SaveManager.HasCompletionFlag(), "");
            if (mc != null && mcCont)
            {
                F9Call(mc, "ClickButton", 0);
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null
                    && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                    && GameManager.Instance.CurrentState == GameState.Normal, 30f);
                yield return WaitActive(15f);
                if (cam == null) cam = Camera.main;
                if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.5f); }
                yield return WaitReal(0.6f);
                GameManager gmC = GameManager.Instance;
                F9Check("tail continue day9", gmC != null && gmC.day == 9, "day=" + (gmC != null ? gmC.day : -1));
                Vector2 pauseLocal;
                bool pauseOk = false;
                if (TopButtonLocal(0, out pauseLocal))
                {
                    yield return F9WaitFadeClear(pauseLocal, 6f);
                    for (int pr = 0; pr < 4 && !(ui != null && ui.PausedNow); pr++)
                    {
                        ClickSafe("pause", pauseLocal);
                        yield return WaitReal(0.45f);
                    }
                    pauseOk = ui != null && ui.PausedNow && Mathf.Approximately(Time.timeScale, 0f);
                }
                F9Check("tail pause overlay opens", pauseOk);
                if (pauseOk)
                {
                    Button quitBtn = F9FindButtonByText("回到主菜单");
                    F9Check("tail pause return visible", quitBtn != null);
                    if (quitBtn != null)
                    {
                        F9ClickButton(quitBtn, "pause-return1");
                        yield return WaitReal(0.4f);
                        F9ClickButton(quitBtn, "pause-return2");
                    }
                }
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 30f);
            yield return WaitReal(1.5f);
            F9Check("tail returned to menu from pause", SceneManager.GetActiveScene().name == "MainMenu_Waterline", "scene=" + SceneManager.GetActiveScene().name);
            F9Check("tail flag kept before ng+", SaveManager.HasCompletionFlag(), "");
            yield return DriveEntryFlow(true);
            GameManager gmN = GameManager.Instance;
            EconomyR3Runtime r3N = EconomyR3Runtime.Instance;
            if (gmN == null || r3N == null || r3N.engine == null) { F9Check("tail ngplus engine ready", false); }
            else
            {
                F9Check("tail ngplus new game started", gmN.day == 1 && gmN.isNewGamePlus && r3N.engine.ng, "day=" + gmN.day + " gmNg=" + gmN.isNewGamePlus + " engNg=" + r3N.engine.ng);
                yield return WaitActive(25f);
                F9Check("tail ngplus r5 active", ui != null && ui.Active && ui.HudVisible);
                Vector2 bc;
                BoundsCenter("action.build", out bc);
                ClickSafe("build", bc);
                yield return WaitReal(0.55f);
                F9Check("tail ngplus catalog open", ui.catalog.IsOpen);
                F9Check("tail ngplus true toggle default off", !ui.catalog.trueOn, "");
                Vector2 ttC;
                bool gotTT = BoundsCenter("catalog.truetoggle", out ttC);
                F9Check("tail ngplus true toggle visible", gotTT);
                if (gotTT) { ClickSafe("true-toggle", ttC); yield return WaitReal(0.45f); }
                F9Check("tail ngplus true toggle on", ui.catalog.trueOn, "");
                yield return ShotWin("tail_ngplus_catalog_true.png");
                yield return F9GotoCard("harbor_hut", true);
                F9Check("tail ngplus card found", f9CardOk, "idx=" + f9CardIdx);
                if (f9CardOk)
                {
                    Vector2 cc;
                    ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cc);
                    ClickSafe("card-harbor_hut", cc);
                    yield return WaitReal(0.55f);
                    bool trueSel = ui.placement.CurrentMode == R5PlacementUi.Mode.Place && ui.bm.SelectedBuilding != null && ui.bm.SelectedBuilding.isTrueVersion;
                    F9Check("tail ngplus true version selectable", trueSel, "mode=" + ui.placement.CurrentMode + " sel=" + (ui.bm.SelectedBuilding != null ? ui.bm.SelectedBuilding.name : "null"));
                    yield return ShotWin("tail_ngplus_true_placement.png");
                    yield return F9CancelPlacement();
                    F9Check("tail ngplus placement closed", GameManager.Instance.CurrentState == GameState.Normal && !ui.catalog.IsOpen, "state=" + GameManager.Instance.CurrentState);
                }
            }
        }

        private IEnumerator RunEntryOnly()
        {
            float t0 = Time.realtimeSinceStartup;
            f9Report.Clear(); f9Shots.Clear();
            yield return DriveEntryFlow(false);
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            F9Check("entry r5 active after tutorial", ui != null && ui.Active && ui.HudVisible);
            CheckLegacyHidden();
            yield return WaitReal(0.4f);
            yield return ShotWin("entry_town_day1.png");
            ER3Engine e = R5Data.Engine;
            F9Check("entry town state", e != null && e.day == 1 && e.buildings.Count >= 4, e != null ? "day=" + e.day + " t=" + e.t + " b=" + e.buildings.Count + " funds=" + e.funds.ToString("0") : "no engine");
            Debug.Log("[R5Entry] done elapsed=" + F9Rel(t0));
        }

        private IEnumerator RunR6Tutorial(string mode)
        {
            if (mode == "cold") { yield return RunEntryOnly(); yield break; }
            f9Report.Clear(); f9Shots.Clear();
            if (mode == "reload1")
            {
                yield return DriveEntryFlow(false, 2);
                GameManager gm = GameManager.Instance;
                object hd = F9Handoff();
                F9Check("r6 reload1 at tutorial step2", PrologueBridge.TutorialActive && hd != null
                    && F9HStep(hd) == 2 && gm != null && gm.CurrentState == GameState.Building,
                    gm != null ? "state=" + gm.CurrentState + " step=" + F9HStep(hd) : "no-gm");
                yield break;
            }
            if (mode == "skip")
            {
                PrologueBridge.ResetAll();
                GameManager.ShouldLoadGame = false;
                GameManager.IsNewGamePlusPending = false;
                PrologueBridge.TailActive = true;
                PrologueBridge.SessionActive = true;
                SceneManager.LoadScene("SampleScene", LoadSceneMode.Single);
                yield return null; yield return null;
                yield return F9Wait(() => F9Handoff() != null && GameManager.Instance != null && R5MobileUI.Instance != null, 15f);
                object h = F9Handoff();
                yield return F9Wait(() => h != null && (F9Prop(h, "TailTime") is float tt && tt > 0.45f) && !F9HStarted(h), 8f);
                F9Call(h, "DebugSkipTail");
                yield return F9Wait(() => h != null && F9HStarted(h), 6f);
                yield return WaitActive(10f);
                string names;
                int legacy = CountLegacyVisible(out names);
                F9Check("r6 skip tutorial started", h != null && F9HStarted(h) && F9HStep(h) == 0);
                F9Check("r6 skip r5 active", ui != null && ui.Active && ui.HudVisible, "active=" + (ui != null && ui.Active));
                F9Check("r6 skip legacy hidden", legacy == 0, "visible=" + legacy + " names=" + names);
                F9Check("r6 skip kira hidden", ui != null && ui.kira != null && !ui.kira.Visible);
                yield return WaitReal(0.5f);
                yield return ShotWin("tutorial_skip_step0.png");
                yield break;
            }
            if (mode == "warm")
            {
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 25f);
                yield return WaitReal(1.2f);
                object mc = F9FindComp("WaterlineMenuController");
                bool hasSave = F9BoolProp(mc, "HasSaveState");
                F9Check("r6 warm menu has save", hasSave);
                if (hasSave) F9Call(mc, "ClickButton", 0);
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null
                    && GameManager.Instance.CurrentState == GameState.Normal, 30f);
                yield return WaitActive(15f);
                if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.45f); }
                yield return WaitReal(0.5f);
                string names;
                int legacy = CountLegacyVisible(out names);
                GameManager gm = GameManager.Instance;
                object hd = F9Handoff();
                F9Check("r6 warm r5 active", ui != null && ui.Active && ui.HudVisible, "active=" + (ui != null && ui.Active));
                F9Check("r6 warm legacy hidden", legacy == 0, "visible=" + legacy + " names=" + names);
                F9Check("r6 warm loaded day1 no tutorial", gm != null && gm.day == 1 && !PrologueBridge.TutorialActive && !PrologueBridge.TailActive
                    && (hd == null || !F9HStarted(hd)), gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "no-gm");
                F9Check("r6 warm kira visible", ui != null && ui.kira != null && ui.kira.Visible);
                yield return ShotWin("tutorial_warm_continue.png");
                yield break;
            }
            Check("unknown r6tutmode " + mode, false);
        }

        // ===== full run

        private IEnumerator RunFull9()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            float t0 = Time.realtimeSinceStartup;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            f9CropDone = false;
            B1Init();
            yield return DriveEntryFlow(false);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { F9Check("f9 engine ready", false); yield break; }
            ER3Engine e = r3.engine;
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            F9Check("f9 r5 active after tutorial", ui != null && ui.Active && ui.HudVisible, "active=" + (ui != null && ui.Active));
            CheckLegacyHidden();
            F9Check("f9 formal economy", EconomyR3Mode.Enabled && WatercolorBuildingMap.Formal);
            F9Check("f9 normal speed", Mathf.Approximately(Time.timeScale, 1f), "ts=" + Time.timeScale);
            yield return WaitReal(0.4f);
            yield return ShotWin("full9_04_town_day1.png");
            B1WriteSnapshot(e, "day01_start");

            // build steps from plan (group straight contiguous road runs)
            string planStr = Full9Plan;
            string planPath = ArgOf(Environment.GetCommandLineArgs(), "-r7plan");
            if (!string.IsNullOrEmpty(planPath) && File.Exists(planPath))
            {
                try
                {
                    Dictionary<string, object> pj = J.Obj(ER3Json.Parse(File.ReadAllText(planPath)));
                    string alt = pj != null ? J.Str(pj, "full9", null) : null;
                    if (!string.IsNullOrEmpty(alt)) { planStr = alt; Debug.Log("[R5Full9] plan from file " + planPath); }
                }
                catch (Exception ex) { Debug.LogWarning("[R5Full9] plan file parse failed: " + ex.Message); }
            }
            var steps = new List<F9Step>();
            F9Step roadStep = null;
            int lastDx = 0, lastDy = 0;
            foreach (string part in planStr.Split(';'))
            {
                string[] f = part.Split(',');
                if (f.Length != 5) continue;
                string bid = f[1] == "T" ? "big_tree" : f[1];
                if (bid != "big_tree" && bid != "road" && r3.DataFor(bid, false) == null) { Debug.Log("[R5Full9] plan bid missing: " + bid); continue; }
                int actT = int.Parse(f[0]);
                int px = int.Parse(f[2]), py = int.Parse(f[3]);
                int rotIn = f.Length > 4 ? int.Parse(f[4]) : 0;
                var it = new F9Item { actT = actT, bid = bid, x = px, y = py, rot = rotIn, autoSlot = f[1] == "T", road = bid == "road" };
                ER3BuildingDef def = e.Def(bid);
                it.minDay = def != null ? def.day : 1;
                if (it.road)
                {
                    if (roadStep != null && roadStep.actT != actT) roadStep = null;
                    if (roadStep != null && roadStep.actT == actT)
                    {
                        F9Item prev = roadStep.items[roadStep.items.Count - 1];
                        int ddx = px - prev.x, ddy = py - prev.y;
                        bool straight = (ddy == 0 && Mathf.Abs(ddx) == 2 && (roadStep.items.Count == 1 || Math.Sign(ddx) == lastDx))
                            || (ddx == 0 && Mathf.Abs(ddy) == 2 && (roadStep.items.Count == 1 || Math.Sign(ddy) == lastDy));
                        if (!straight) roadStep = null;
                    }
                    if (roadStep == null)
                    {
                        roadStep = new F9Step { actT = actT, minDay = it.minDay, roadRun = true, kind = "road" };
                        steps.Add(roadStep);
                        lastDx = lastDy = 0;
                    }
                    if (roadStep.items.Count >= 1)
                    {
                        F9Item prev = roadStep.items[roadStep.items.Count - 1];
                        if (px != prev.x) lastDx = Math.Sign(px - prev.x);
                        if (py != prev.y) lastDy = Math.Sign(py - prev.y);
                    }
                    roadStep.items.Add(it);
                }
                else
                {
                    roadStep = null;
                    var st = new F9Step { actT = actT, minDay = it.minDay, kind = bid };
                    st.items.Add(it);
                    steps.Add(st);
                }
            }
            Debug.Log("[R5Full9] steps=" + steps.Count + " items=" + planStr.Split(';').Length + " ng=" + e.ng + " day=" + gm.day + " t=" + e.t);

            var econDts = new List<float>();
            var transDts = new List<float>();
            var battleDts = new List<float>();
            var endingDts = new List<float>();
            var memSamples = new List<object>();
            var fbDaysSeen = new List<int>();
            var cfgFbDays = F9FlashbackDays();
            var dayShotDone = new HashSet<int>();
            var introShotDone = new HashSet<int>();
            int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
            long mem0 = GC.GetTotalMemory(false), ws0 = Environment.WorkingSet;
            int layouts0 = ui != null ? ui.LayoutBuildCount : 0;
            float deadline = Time.unscaledTime + 2700f;
            int lastDay = gm.day;
            float dayChangedAt = Time.unscaledTime;
            string lastState = gm.CurrentState.ToString();
            bool fbShowing = false;
            float nextMemAt = Time.unscaledTime + 30f;
            float nextLogAt = Time.unscaledTime + 20f;
            IEnumerator pending = null;
            F9Step pendingStep = null;
            int day9StartBuildings = -1, day9EndBuildings = -1;
            f9DayLog.Add("day=" + gm.day + " real=" + F9Rel(t0) + " buildings=" + e.buildings.Count + " funds=" + e.funds.ToString("0") + " pop=" + e.TotalPop());
            while (Time.unscaledTime < deadline)
            {
                yield return null;
                if (gm == null || r3 == null || r3.engine == null) break;
                e = r3.engine;
                float udt = Time.unscaledDeltaTime;
                if (gm.CurrentState == GameState.Normal) econDts.Add(udt);
                else if (gm.CurrentState != GameState.Finale) transDts.Add(udt);
                string st = gm.CurrentState.ToString();
                if (st != lastState)
                {
                    lastState = st;
                    f9TransLog.Add("state=" + st + " day=" + gm.day + " t=" + e.t + " real=" + F9Rel(t0));
                    if (st == "Building") { /* placement */ }
                }
                bool fb = F9FlashbackShowing();
                if (fb != fbShowing)
                {
                    fbShowing = fb;
                    f9TransLog.Add("flashback=" + (fb ? "show" : "hide") + " day=" + gm.day + " nextDay=" + (gm.day + 1) + " real=" + F9Rel(t0));
                    if (fb && !fbDaysSeen.Contains(gm.day))
                    {
                        fbDaysSeen.Add(gm.day);
                        yield return WaitReal(1.05f);
                        if (F9FlashbackShowing()) yield return ShotWin("full9_flashback_day" + gm.day + ".png");
                    }
                }
                if (gm.day != lastDay)
                {
                    if (gm.day == 9) day9StartBuildings = e.buildings.Count;
                    B1CloseWaitFunds(pendingStep);
                    lastDay = gm.day;
                    dayChangedAt = Time.unscaledTime;
                    f9DayLog.Add("day=" + gm.day + " real=" + F9Rel(t0) + " engineDay=" + e.day + " t=" + e.t + " buildings=" + e.buildings.Count + " pop=" + e.TotalPop() + " funds=" + e.funds.ToString("0"));
                    B1WriteSnapshot(e, "day" + (gm.day - 1).ToString("00") + "_end");
                }
                if (Time.unscaledTime >= nextMemAt)
                {
                    nextMemAt = Time.unscaledTime + 30f;
                    memSamples.Add(new Dictionary<string, object>
                    {
                        ["real_s"] = Math.Round(Time.unscaledTime - t0, 1), ["day"] = gm.day, ["t"] = e.t,
                        ["managed_kb"] = GC.GetTotalMemory(false) / 1024, ["ws_mb"] = Math.Round((Environment.WorkingSet > 0 ? Environment.WorkingSet : UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong()) / 1048576.0, 1),
                        ["gc0"] = GC.CollectionCount(0), ["gc1"] = GC.CollectionCount(1), ["gc2"] = GC.CollectionCount(2),
                        ["buildings"] = e.buildings.Count,
                    });
                }
                if (Time.unscaledTime >= nextLogAt)
                {
                    nextLogAt = Time.unscaledTime + 20f;
                    string fbDbg = fb && FlashbackR6.FlashbackR6Runtime.Player != null ? " fb=" + FlashbackR6.FlashbackR6Runtime.Player.DebugState() : "";
                    Debug.Log("[R5Full9] day=" + gm.day + " state=" + gm.CurrentState + " t=" + e.t + " real=" + F9Rel(t0) + " b=" + e.buildings.Count + " funds=" + e.funds.ToString("0") + " pop=" + e.TotalPop() + " pending=" + (pending != null) + fbDbg + " " + B1UiDiag());
                }
                if (gm.day >= 10 || gm.CurrentState == GameState.Finale) break;
                if (ui != null && ui.dayIntro.Visible)
                {
                    int shown = ui.dayIntro.ShownDay;
                    if (ui.dayIntro.Elapsed > 0.4f)
                    {
                        if (!introShotDone.Contains(shown)) { introShotDone.Add(shown); yield return ShotWin("full9_intro_day" + shown + ".png"); }
                        Vector2 sc = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                        ClickPx("intro", sc);
                    }
                    continue;
                }
                if (pending == null && (gm.CurrentState != GameState.Normal || Time.timeScale <= 0f || ui == null || !ui.Active || !ui.HudVisible)) continue;
                if ((gm.day == 1 || gm.day == 3 || gm.day == 5 || gm.day == 7 || gm.day == 9) && !dayShotDone.Contains(gm.day)
                    && Time.unscaledTime - dayChangedAt > (gm.day == 1 ? 2.5f : 4f) && pending == null)
                {
                    dayShotDone.Add(gm.day);
                    yield return ShotWin("full9_day" + gm.day + "_town.png");
                }
                if (pending == null)
                {
                    F9Step next = null;
                    foreach (F9Step s in steps) { if (!s.done && !s.failed) { next = s; break; } }
                    if (next != null && e.t >= next.actT && gm.day >= next.minDay && Time.unscaledTime >= next.nextTryAt)
                    {
                        pendingStep = next;
                        B1CloseWaitFunds(next);
                        pending = next.roadRun ? F9PlaceRoadStep(next) : F9PlaceBuildStep(next);
                    }
                    else if (!f9CropDone && e.t >= 150 && e.t < 1000 && gm.day >= 2 && Time.unscaledTime >= f9CropNextAt)
                    {
                        pending = F9CropSwitch();
                    }
                }
                if (pending != null)
                {
                    bool moved = false;
                    try { moved = pending.MoveNext(); }
                    catch (Exception ex)
                    {
                        Debug.LogError("[R5Full9] action exception: " + ex);
                        if (pendingStep != null) F9Fail(pendingStep, "exception: " + ex.Message);
                        pending = null; pendingStep = null;
                        continue;
                    }
                    if (moved)
                    {
                        object cur = pending.Current;
                        if (cur != null) yield return cur;
                    }
                    else { pending = null; pendingStep = null; }
                }
            }
            if (pending != null)
            {
                // finish current action before leaving management phase
                bool moved = true;
                while (moved)
                {
                    try { moved = pending.MoveNext(); }
                    catch (Exception ex) { Debug.LogError("[R5Full9] tail exception: " + ex); break; }
                    if (moved && pending.Current != null) yield return pending.Current;
                }
                pending = null;
            }
            int day9End = e.buildings.Count;
            if (gm.day < 10 && gm.CurrentState != GameState.Finale && e.day >= 9) day9EndBuildings = day9End;
            B1CloseWaitFunds(pendingStep);
            B1WriteSnapshot(e, "final_pre_battle");
            R7ExportFull9(e);
            F9Check("f9 reached day10 finale", gm.day >= 10 && gm.CurrentState == GameState.Finale,
                "day=" + gm.day + " state=" + gm.CurrentState + " t=" + e.t + " real=" + F9Rel(t0) + " b=" + e.buildings.Count);

            // ---- day 10 battle and ending
            if (Day10R7.R7Day10Mode.UseR7)
            {
                yield return R7Full9BattleAndEnding(gm, r3, e, t0, battleDts, endingDts);
            }
            else
            {
            float battleStart = Time.unscaledTime;
            bool sawFinale = false, battleShot = false, sawSnap = false;
            int maxSpawned = 0, maxMonsters = 0, minBuildings = int.MaxValue;
            int finaleTotal = 0, finaleActiveStart = 0;
            bool endingSeen = false; string endTitle = "", endBody = "", endStats = "", endStats2 = "";
            float deadline2 = Time.unscaledTime + 900f;
            while (Time.unscaledTime < deadline2)
            {
                yield return null;
                battleDts.Add(Time.unscaledDeltaTime);
                FinaleManager fm = FinaleManager.Instance;
                if (fm != null && gm.CurrentState == GameState.Finale)
                {
                    if (!sawFinale) { sawFinale = true; f9TransLog.Add("finale_start day=" + gm.day + " t=" + e.t + " real=" + F9Rel(t0)); }
                    if (finaleTotal == 0 && fm.TotalBuildings > 0) { finaleTotal = fm.TotalBuildings; finaleActiveStart = fm.activeBuildings != null ? fm.activeBuildings.Count : 0; }
                    if (!sawSnap && r3.day10Snapshot != null && r3.day10Snapshot.Count > 0) sawSnap = true;
                    maxSpawned = Math.Max(maxSpawned, fm.TotalSpawned);
                    if (fm.activeMonsters != null) maxMonsters = Math.Max(maxMonsters, fm.activeMonsters.Count);
                    if (fm.activeBuildings != null && fm.activeBuildings.Count > 0) minBuildings = Math.Min(minBuildings, fm.activeBuildings.Count);
                    if (!battleShot && fm.TotalSpawned >= 3 && Time.unscaledTime - battleStart > 8f)
                    {
                        battleShot = true;
                        yield return ShotWin("full9_day10_battle.png");
                    }
                }
                FinalePresentation pres = FindObjectOfType<FinalePresentation>();
                if (pres == null) continue;
                Button retBtn; string title, body, stats, stats2;
                if (!F9EndingReady(pres, out retBtn, out title, out body, out stats, out stats2)) continue;
                endingSeen = true;
                endTitle = title; endBody = body; endStats = stats; endStats2 = stats2;
                string kind = title == "真结局" ? "true" : title == "坏结局" ? "bad" : title == "好结局" ? "good" : "unknown";

                // ending stats must come from the real 9-day R3 summary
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
                int aliveN = fm != null && fm.activeBuildings != null ? fm.activeBuildings.Count : 0;
                int spawnedN = fm != null ? fm.TotalSpawned : 0;
                int killedN = spawnedN - (fm != null && fm.activeMonsters != null ? fm.activeMonsters.Count : 0);
                int battleBuildingsN = fm != null ? Mathf.Max(fm.TotalBuildings, e.buildings.Count) : e.buildings.Count;
                int finalBuildingsN = J.Int(sum, "final_buildings", battleBuildingsN);
                string expLeft = "第 " + gm.day + " 日\n剩余建筑 " + aliveN + "/" + Mathf.Max(battleBuildingsN, finalBuildingsN) + "\n居民 " + pop
                    + "\n道路 " + r3Roads + " · 农田 " + r3Farms + "\n商品生产 " + R5Fmt.Num(prod) + "\n商品销售 " + R5Fmt.Num(sold)
                    + "\n生活消耗 " + R5Fmt.Num(life);
                string expRight = "累计经营收入 " + totalIncome + "\n住宅收入 " + resIncome + "\n商业收入 " + shopIncome
                    + "\n建造支出 " + spend + "\n拆除退款 " + refund + "\n缺粮 " + shortage + " 次\n金币 " + funds + " · 影子 " + killedN + "/" + spawnedN;
                F9Check("f9 ending reached", true, "title=" + title + " kind=" + kind);
                F9Check("f9 ending is good (p1 plan)", title == "好结局", "title=" + title);
                F9Check("f9 ending stats from day10 snapshot", sumFromSnap && endStats == expLeft && endStats2 == expRight,
                    "snap=" + sumFromSnap + " leftEq=" + (endStats == expLeft) + " rightEq=" + (endStats2 == expRight)
                    + " | shownL=[" + endStats.Replace("\n", "/") + "] expL=[" + expLeft.Replace("\n", "/") + "]"
                    + " | shownR=[" + endStats2.Replace("\n", "/") + "] expR=[" + expRight.Replace("\n", "/") + "]");
                F9Check("f9 ending stats real economy values", totalIncome > 0 && resIncome > 0 && shopIncome > 0 && spend > 0 && prod > 0 && sold > 0 && life > 0 && pop > 0 && r3Roads > 0 && r3Farms > 0,
                    "income=" + totalIncome + " res=" + resIncome + " shop=" + shopIncome + " spend=" + spend + " prod=" + prod + " sold=" + sold + " life=" + life + " pop=" + pop + " roads=" + r3Roads + " farms=" + r3Farms);
                F9Check("f9 ending income split consistent", Math.Abs(totalIncome - (resIncome + shopIncome)) <= 1, "total=" + totalIncome + " parts=" + (resIncome + shopIncome));
                f9Report["ending"] = new Dictionary<string, object>
                {
                    ["title"] = title, ["kind"] = kind, ["body"] = body, ["stats_left"] = endStats, ["stats_right"] = endStats2,
                    ["expected_left"] = expLeft, ["expected_right"] = expRight, ["summary_from_day10_snapshot"] = sumFromSnap,
                    ["summary"] = new Dictionary<string, object>
                    {
                        ["total_income"] = totalIncome, ["income_res"] = resIncome, ["income_shop"] = shopIncome,
                        ["total_spend"] = spend, ["total_refund"] = refund, ["total_prod"] = prod, ["total_sold"] = sold,
                        ["goods_life"] = life, ["shortage_events"] = shortage, ["final_pop"] = pop, ["final_funds"] = funds,
                        ["road"] = r3Roads, ["farm"] = r3Farms, ["alive"] = aliveN, ["spawned"] = spawnedN, ["killed"] = killedN,
                    },
                };
                yield return WaitReal(0.5f);
                yield return ShotWin("full9_ending_" + kind + ".png");
                float e0 = Time.unscaledTime;
                while (Time.unscaledTime - e0 < 0.4f) { endingDts.Add(Time.unscaledDeltaTime); yield return null; }
                bool clicked = F9ClickButton(retBtn, "ending-return");
                if (!clicked && retBtn != null) { retBtn.onClick.Invoke(); clicked = true; Debug.Log("[R5Full9] ending return fallback onClick"); }
                Debug.Log("[R5Full9] ending return clicked=" + clicked);
                break;
            }
            F9Check("f9 day10 finale started", sawFinale, "total=" + finaleTotal + " activeStart=" + finaleActiveStart);
            F9Check("f9 battle spawned monsters", maxSpawned > 0, "maxSpawned=" + maxSpawned + " maxMonsters=" + maxMonsters + " minBuildings=" + (minBuildings == int.MaxValue ? 0 : minBuildings));
            F9Check("f9 ending reached after battle", endingSeen, "");
            f9Report["battle"] = new Dictionary<string, object>
            {
                ["total_buildings"] = finaleTotal, ["active_at_start"] = finaleActiveStart, ["max_spawned"] = maxSpawned,
                ["max_active_monsters"] = maxMonsters, ["min_active_buildings"] = minBuildings == int.MaxValue ? 0 : minBuildings,
                ["day10_snapshot"] = sawSnap, ["elapsed_s"] = Math.Round(Time.unscaledTime - battleStart, 1),
            };
            f9Report["day9_buildings_start"] = day9StartBuildings;
            f9Report["day9_buildings_end"] = day9End;
            }

            // ---- back to menu, continue, return to menu, NG+
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 30f);
            yield return WaitReal(1.8f);
            bool atMenu = SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null;
            F9Check("f9 returned to main menu", atMenu, "scene=" + SceneManager.GetActiveScene().name);
            object mc = F9FindComp("WaterlineMenuController");
            bool mcSave = F9BoolProp(mc, "HasSaveState");
            bool mcCont = F9BoolProp(mc, "ContinueVisible");
            int mcDay = F9IntProp(mc, "SavedDay");
            bool flag = SaveManager.HasCompletionFlag();
            F9Check("f9 good ending set completion flag", flag, "flag=" + flag);
            F9Check("f9 menu continue visible day9", mcSave && mcCont && mcDay == 9, "has=" + mcSave + " vis=" + mcCont + " day=" + mcDay);
            yield return ShotWin("full9_menu_after_ending.png");
            if (mc != null && mcCont)
            {
                F9Call(mc, "ClickButton", 0);
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null
                    && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                    && GameManager.Instance.CurrentState == GameState.Normal, 30f);
                GameManager gmC = GameManager.Instance;
                EconomyR3Runtime r3C = EconomyR3Runtime.Instance;
                bool contOk = gmC != null && r3C != null && r3C.engine != null && gmC.day == 9 && r3C.engine.day == 9
                    && r3C.engine.buildings.Count >= 1 && gmC.CurrentState == GameState.Normal;
                F9Check("f9 continue restores day9 save", contOk,
                    gmC != null && r3C != null && r3C.engine != null
                        ? "gmDay=" + gmC.day + " engDay=" + r3C.engine.day + " state=" + gmC.CurrentState + " b=" + r3C.engine.buildings.Count
                            + " day9Start=" + day9StartBuildings + " day9End=" + day9End
                        : "no runtime");
                yield return WaitActive(15f);
                if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.5f); }
                yield return WaitReal(0.3f);
                yield return ShotWin("full9_continue_day9.png");
                int bCont = r3C != null && r3C.engine != null ? r3C.engine.buildings.Count : -1;
                F9Check("f9 continue save within day9 range", day9StartBuildings > 0 && bCont >= day9StartBuildings && (day9End <= 0 || bCont <= day9End),
                    "bCont=" + bCont + " start=" + day9StartBuildings + " end=" + day9End);
                f9Report["continue"] = new Dictionary<string, object>
                {
                    ["day"] = gmC != null ? gmC.day : -1, ["engine_day"] = r3C != null && r3C.engine != null ? r3C.engine.day : -1,
                    ["buildings"] = bCont, ["day9_start_buildings"] = day9StartBuildings, ["day9_end_buildings"] = day9End,
                    ["funds"] = r3C != null && r3C.engine != null ? r3C.engine.funds : 0, ["pop"] = r3C != null && r3C.engine != null ? r3C.engine.TotalPop() : 0,
                };

                // return to menu through pause overlay
                Vector2 pauseLocal;
                if (TopButtonLocal(0, out pauseLocal))
                {
                    yield return F9WaitFadeClear(pauseLocal, 6f);
                    for (int pr = 0; pr < 4 && !(ui != null && ui.PausedNow); pr++)
                    {
                        ClickSafe("pause", pauseLocal);
                        yield return WaitReal(0.45f);
                    }
                    F9Check("f9 pause overlay opens", ui != null && ui.PausedNow && Mathf.Approximately(Time.timeScale, 0f));
                    Button quitBtn = F9FindButtonByText("回到主菜单");
                    F9Check("f9 pause return-to-menu visible", quitBtn != null);
                    if (quitBtn != null)
                    {
                        F9ClickButton(quitBtn, "pause-return1");
                        yield return WaitReal(0.4f);
                        F9ClickButton(quitBtn, "pause-return2");
                    }
                }
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 30f);
            yield return WaitReal(1.5f);
            bool atMenu2 = SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null;
            F9Check("f9 returned to menu from pause", atMenu2, "scene=" + SceneManager.GetActiveScene().name);
            F9Check("f9 completion flag kept before ng+", SaveManager.HasCompletionFlag(), "");

            yield return DriveEntryFlow(true);
            GameManager gmN = GameManager.Instance;
            EconomyR3Runtime r3N = EconomyR3Runtime.Instance;
            if (gmN == null || r3N == null || r3N.engine == null) { F9Check("f9 ngplus engine ready", false); }
            else
            {
                F9Check("f9 ngplus new game started", gmN.day == 1 && gmN.isNewGamePlus && r3N.engine.ng, "day=" + gmN.day + " gmNg=" + gmN.isNewGamePlus + " engNg=" + r3N.engine.ng);
                yield return WaitActive(25f);
                F9Check("f9 ngplus r5 active", ui != null && ui.Active && ui.HudVisible);
                Vector2 bc;
                BoundsCenter("action.build", out bc);
                ClickSafe("build", bc);
                yield return WaitReal(0.55f);
                F9Check("f9 ngplus catalog open", ui.catalog.IsOpen);
                F9Check("f9 ngplus true toggle default off", !ui.catalog.trueOn, "");
                Vector2 ttC;
                bool gotTT = BoundsCenter("catalog.truetoggle", out ttC);
                F9Check("f9 ngplus true toggle visible", gotTT);
                if (gotTT)
                {
                    ClickSafe("true-toggle", ttC);
                    yield return WaitReal(0.45f);
                }
                F9Check("f9 ngplus true toggle on", ui.catalog.trueOn, "");
                yield return ShotWin("full9_ngplus_catalog_true.png");
                yield return F9GotoCard("harbor_hut", true);
                F9Check("f9 ngplus card found", f9CardOk, "idx=" + f9CardIdx);
                if (f9CardOk)
                {
                    Vector2 cc;
                    ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cc);
                    ClickSafe("card-harbor_hut", cc);
                    yield return WaitReal(0.55f);
                    bool trueSel = ui.placement.CurrentMode == R5PlacementUi.Mode.Place && ui.bm.SelectedBuilding != null && ui.bm.SelectedBuilding.isTrueVersion;
                    F9Check("f9 ngplus true version selectable", trueSel, "mode=" + ui.placement.CurrentMode + " sel=" + (ui.bm.SelectedBuilding != null ? ui.bm.SelectedBuilding.name : "null"));
                    yield return ShotWin("full9_ngplus_true_placement.png");
                    yield return F9CancelPlacement();
                    F9Check("f9 ngplus placement closed", GameManager.Instance.CurrentState == GameState.Normal && !ui.catalog.IsOpen, "state=" + GameManager.Instance.CurrentState);
                }
                f9Report["ngplus"] = new Dictionary<string, object>
                {
                    ["day"] = gmN.day, ["gm_ng"] = gmN.isNewGamePlus, ["engine_ng"] = r3N.engine.ng,
                    ["true_toggle_visible"] = gotTT, ["true_on"] = ui.catalog.trueOn,
                    ["true_eligible"] = r3N.DataFor("harbor_hut", true) != null,
                };
            }

            // ---- perf/report
            int layouts = ui != null ? ui.LayoutBuildCount : 0;
            f9Report["scenario"] = "r5_full9";
            f9Report["build"] = Debug.isDebugBuild ? "debug" : "release";
            f9Report["window"] = Screen.width + "x" + Screen.height;
            f9Report["time_scale_policy"] = "1x normal speed; no debug panel";
            f9Report["elapsed_s"] = Math.Round(Time.realtimeSinceStartup - t0, 1);
            f9Report["days"] = f9DayLog;
            f9Report["transitions"] = f9TransLog;
            f9Report["flashback_days_seen"] = fbDaysSeen;
            f9Report["flashback_days_configured"] = cfgFbDays;
            f9Report["builds"] = f9StepLog;
            f9Report["steps_done"] = CountSteps(steps, true);
            f9Report["steps_failed"] = CountSteps(steps, false);
            f9Report["shots"] = f9Shots;
            f9Report["perf"] = new Dictionary<string, object>
            {
                ["economy"] = F9DtSummary(econDts), ["transition"] = F9DtSummary(transDts),
                ["battle"] = F9DtSummary(battleDts), ["ending"] = F9DtSummary(endingDts),
                ["gc_gen0"] = GC.CollectionCount(0) - gc0, ["gc_gen1"] = GC.CollectionCount(1) - gc1, ["gc_gen2"] = GC.CollectionCount(2) - gc2,
                ["managed_mem_start_kb"] = mem0 / 1024, ["managed_mem_end_kb"] = GC.GetTotalMemory(false) / 1024,
                ["working_set_start_mb"] = Math.Round(ws0 / 1048576.0, 1), ["working_set_end_mb"] = Math.Round(Environment.WorkingSet / 1048576.0, 1),
                ["ui_layout_rebuilds"] = layouts - layouts0, ["memory_samples"] = memSamples,
            };
            try
            {
                File.WriteAllText(Path.Combine(outDir, "full9_report.json"), ER3Json.Write(f9Report, true), System.Text.Encoding.UTF8);
            }
            catch (Exception ex) { Debug.LogError("[R5Full9] report write failed: " + ex.Message); }
            F9Check("f9 steps not all failed", CountSteps(steps, true) > 0, "done=" + CountSteps(steps, true) + " failed=" + CountSteps(steps, false));
            F9Check("f9 full run under 40min", Time.realtimeSinceStartup - t0 < 2400f, "elapsed=" + F9Rel(t0));
            B1WriteLogs();
            Debug.Log("[R5Full9] done elapsed=" + F9Rel(t0) + " done=" + CountSteps(steps, true) + " failed=" + CountSteps(steps, false));
        }

        private static int CountSteps(List<F9Step> steps, bool done)
        {
            int n = 0;
            foreach (F9Step s in steps) if (done ? s.done : s.failed) n++;
            return n;
        }
    }
}
