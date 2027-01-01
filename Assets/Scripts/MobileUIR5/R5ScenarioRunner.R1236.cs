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
    // R12.3.6 evidence scenarios: menu bubbles/mask, HUD hidden entries and swapped time controls.
    public partial class R5ScenarioRunner
    {
        private static object R1236Field(object o, string name)
        {
            if (o == null) return null;
            Type t = o.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null) return f.GetValue(o);
                t = t.BaseType;
            }
            return null;
        }

        private static float R1236Float(object o, string name, float def = -1f)
        {
            object v = R1236Field(o, name);
            return v is float f ? f : def;
        }

        private static string R1236Label(object btn)
        {
            object lab = R1236Field(btn, "label");
            if (lab == null) return "";
            object txt = F9Prop(lab, "text");
            return txt as string ?? "";
        }

        private static object R1236WbCall(object b, string m)
        {
            if (b == null) return null;
            MethodInfo mi = b.GetType().GetMethod(m, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return mi != null ? mi.Invoke(b, null) : null;
        }

        private static IList R1236BurstList()
        {
            object v = F9StaticField("WaterlineButton", "BurstSamples");
            return v as IList;
        }

        private static void R1236BurstClear()
        {
            Type t = F9Type("WaterlineButton");
            if (t == null) return;
            MethodInfo m = t.GetMethod("ClearBurstSamples", BindingFlags.Static | BindingFlags.Public);
            if (m != null) m.Invoke(null, null);
        }

        private static string R1236BurstDump()
        {
            Type t = F9Type("WaterlineButton");
            if (t == null) return "";
            MethodInfo m = t.GetMethod("DumpBurstSamples", BindingFlags.Static | BindingFlags.Public);
            if (m == null) return "";
            return m.Invoke(null, new object[] { "burst,trigger,slot,preset,count,delay,x,y,size,vx,vy,life,alpha" }) as string ?? "";
        }

        private static object R1236RowField(object row, string name)
        {
            FieldInfo f = row.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public);
            return f != null ? f.GetValue(row) : null;
        }

        private IEnumerator RunR1236Menu()
        {
            f9Report.Clear(); f9Shots.Clear();
            CultureInfo inv = CultureInfo.InvariantCulture;
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1236 menu reaches MainMenu", ctrl != null && SceneManager.GetActiveScene().name == "MainMenu_Waterline", "scene=" + SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            yield return WaitReal(2.2f);
            Type wbType = F9Type("WaterlineButton");
            var btns = new List<object>();
            if (wbType != null)
            {
                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsByType(wbType, FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    btns.Add(o);
            }
            btns.Sort((a, b) => Convert.ToInt32(F9Prop(a, "SlotIndex")).CompareTo(Convert.ToInt32(F9Prop(b, "SlotIndex"))));
            Check("r1236 menu buttons found", btns.Count >= 5, "count=" + btns.Count);
            R1236BurstClear();
            IList rows = R1236BurstList();
            int cyclesDone = 0;
            var counts = new HashSet<int>();
            var presets = new HashSet<string>();
            var sizesAll = new HashSet<int>();
            var dirsAll = new HashSet<int>();
            var summary = new List<string> { "slot,label,bursts,droplets,distinct_counts,distinct_presets,distinct_sizes,distinct_dirs,max_grow,last_preset" };
            for (int bi = 0; bi < btns.Count; bi++)
            {
                object b = btns[bi];
                int before = rows != null ? rows.Count : 0;
                float maxGrow = 0f;
                for (int c = 0; c < 12; c++)
                {
                    R1236WbCall(b, "SimulateEnter");
                    yield return WaitReal(0.55f);
                    maxGrow = Mathf.Max(maxGrow, R1236Float(b, "grow", 0f));
                    R1236WbCall(b, "SimulateExit");
                    yield return WaitReal(0.5f);
                    R1236WbCall(b, "SimulateEnter");
                    yield return WaitReal(0.22f);
                    R1236WbCall(b, "SimulateExit");
                    yield return WaitReal(0.12f);
                    cyclesDone++;
                }
                var seenBurst = new HashSet<int>();
                var bCounts = new HashSet<int>(); var bPresets = new HashSet<string>(); var bSizes = new HashSet<int>(); var bDirs = new HashSet<int>();
                int after = rows != null ? rows.Count : 0;
                for (int i = before; i < after; i++)
                {
                    object row = rows[i];
                    seenBurst.Add(Convert.ToInt32(R1236RowField(row, "burst")));
                    int ct = Convert.ToInt32(R1236RowField(row, "count"));
                    string pr = Convert.ToString(R1236RowField(row, "preset"));
                    counts.Add(ct); presets.Add(pr); bCounts.Add(ct); bPresets.Add(pr);
                    float sz = Convert.ToSingle(R1236RowField(row, "size"));
                    float vx = Convert.ToSingle(R1236RowField(row, "vx"));
                    float vy = Convert.ToSingle(R1236RowField(row, "vy"));
                    int szi = Mathf.RoundToInt(sz * 10f);
                    sizesAll.Add(szi); bSizes.Add(szi);
                    int ang = Mathf.RoundToInt(Mathf.Atan2(vy, vx) * 100f);
                    dirsAll.Add(ang); bDirs.Add(ang);
                }
                int slot = Convert.ToInt32(F9Prop(b, "SlotIndex"));
                string label = R1236Label(b);
                string lastPreset = Convert.ToString(F9Prop(b, "LastBurstPreset") ?? "");
                int droplets = after - before;
                summary.Add(slot + "," + CsvField(label) + "," + seenBurst.Count + "," + droplets + "," + bCounts.Count + "," + bPresets.Count + "," + bSizes.Count + "," + bDirs.Count + "," + maxGrow.ToString("0.00", inv) + "," + lastPreset);
                Check("r1236 menu bubbles slot " + slot + " " + label, seenBurst.Count >= 20 && droplets >= 40 && maxGrow > 0.8f,
                    "bursts=" + seenBurst.Count + " droplets=" + droplets + " presets=" + bPresets.Count + " maxGrow=" + maxGrow.ToString("0.00", inv));
                yield return WaitReal(0.12f);
            }
            string csvPath = Path.Combine(outDir, "button_burst_samples.csv");
            try
            {
                File.WriteAllText(csvPath, R1236BurstDump(), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(outDir, "button_burst_summary.csv"), string.Join("\n", summary) + "\n", new UTF8Encoding(false));
            }
            catch (Exception ex) { Check("r1236 menu burst csv written", false, ex.Message); }
            Check("r1236 menu burst csv exists", File.Exists(csvPath), csvPath);
            Check("r1236 menu burst variety counts", counts.Count >= 6, "distinctCounts=" + counts.Count);
            Check("r1236 menu burst variety presets", presets.Count >= 3, "presets=" + presets.Count + " list=" + string.Join("/", new List<string>(presets).ToArray()));
            Check("r1236 menu burst variety sizes", sizesAll.Count >= 20, "distinctSizes=" + sizesAll.Count);
            Check("r1236 menu burst variety directions", dirsAll.Count >= 24, "distinctAngles=" + dirsAll.Count);
            Check("r1236 menu all buttons cycles", cyclesDone == btns.Count * 12, "cycles=" + cyclesDone);
            yield return ShotWin("menu_bubbles_after_cycles.png");

            // surface-scratch mask: material _Grow must follow grow 0/25/50/75/100%
            object pick = null;
            for (int i = 0; i < btns.Count; i++) if (R1236Label(btns[i]).Contains("新游戏")) { pick = btns[i]; break; }
            if (pick == null && btns.Count > 1) pick = btns[1];
            Check("r1236 menu mask button picked", pick != null, pick != null ? R1236Label(pick) : "none");
            if (pick != null)
            {
                for (int i = 0; i < btns.Count; i++) if (btns[i] != pick) R1236WbCall(btns[i], "SimulateExit");
                Material mat = R1236Field(pick, "bubbleMaterial") as Material;
                Check("r1236 menu mask material", mat != null && mat.HasProperty("_Grow"), mat != null ? mat.name : "null");
                R1236WbCall(pick, "SimulateExit");
                float wait0 = Time.unscaledTime + 1.2f;
                while (Time.unscaledTime < wait0) yield return null;
                var growRows = new List<string> { "label,target,actual_grow,mat_grow,shot" };
                float[] targets = { 0f, 0.25f, 0.5f, 0.75f, 1f };
                int[] captured = new int[targets.Length];
                string[] shots = { "bubble_grow_00.png", "bubble_grow_25.png", "bubble_grow_50.png", "bubble_grow_75.png", "bubble_grow_100.png" };
                float g0 = R1236Float(pick, "grow", -1f);
                float m0 = mat != null ? mat.GetFloat("_Grow") : -1f;
                yield return ShotWin(shots[0]);
                growRows.Add(CsvField(R1236Label(pick)) + ",0," + g0.ToString("0.000", inv) + "," + m0.ToString("0.000", inv) + "," + shots[0]);
                captured[0] = 1;
                Check("r1236 mask grow 0 hidden", Mathf.Abs(m0) < 0.02f, "matGrow=" + m0.ToString("0.000", inv));
                R1236WbCall(pick, "SimulateEnter");
                float tEnd = Time.unscaledTime + 2.4f;
                while (Time.unscaledTime < tEnd)
                {
                    float g = R1236Float(pick, "grow", 0f);
                    for (int ti = 1; ti < targets.Length; ti++)
                    {
                        if (captured[ti] != 0 || g < targets[ti] - 0.05f) continue;
                        float gNow = R1236Float(pick, "grow", 0f);
                        float mNow = mat != null ? mat.GetFloat("_Grow") : -1f;
                        yield return ShotWin(shots[ti]);
                        growRows.Add(CsvField(R1236Label(pick)) + "," + targets[ti].ToString("0.00", inv) + "," + gNow.ToString("0.000", inv) + "," + mNow.ToString("0.000", inv) + "," + shots[ti]);
                        captured[ti] = 1;
                    }
                    if (captured[1] + captured[2] + captured[3] + captured[4] == 4) break;
                    yield return null;
                }
                try { File.WriteAllText(Path.Combine(outDir, "bubble_grow_mask.csv"), string.Join("\n", growRows) + "\n", new UTF8Encoding(false)); } catch { }
                bool allCap = captured[1] + captured[2] + captured[3] + captured[4] == 4;
                Check("r1236 mask grow growth captured", allCap, "cap=" + captured[1] + captured[2] + captured[3] + captured[4]);
                yield return WaitReal(0.5f);
                float gFull = R1236Float(pick, "grow", -1f);
                float mFull = mat != null ? mat.GetFloat("_Grow") : -1f;
                Check("r1236 mask grow 100 follows grow", gFull > 0.9f && Mathf.Abs(mFull - gFull) < 0.08f, "grow=" + gFull.ToString("0.000", inv) + " mat=" + mFull.ToString("0.000", inv));
                R1236WbCall(pick, "SimulateExit");
                yield return WaitReal(0.8f);
                float mAfter = mat != null ? mat.GetFloat("_Grow") : -1f;
                Check("r1236 mask grow 0 after exit", mAfter < 0.05f, "mat=" + mAfter.ToString("0.000", inv));
                yield return ShotWin("bubble_grow_00_after_exit.png");
            }
            yield return WaitReal(0.4f);
            Debug.Log("[R1236Menu] done buttons=" + btns.Count + " cycles=" + cyclesDone);
        }

        private IEnumerator RunR1236Hud()
        {
            yield return WaitActive();
            yield return StageTown();
            yield return WaitActive();
            ui = R5MobileUI.Instance;
            yield return PrepareDay(2);
            ui = R5MobileUI.Instance;
            if (ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            ui.touch.InjectMode = true;
            int[][] sizes = { new[] { Screen.width, Screen.height } };
            CultureInfo inv = CultureInfo.InvariantCulture;
            var rows = new List<string> { "resolution,plan_entry_visible,combo_visible,tutorial_banner_visible,speed_x,gear_x,gear_y,speed_left_of_gear,resources_center_off_px,bar0_w,bar1_w,date_visible,res_visible,buttons_visible" };
            bool allHidden = true, allSwap = true, allCentered = true;
            foreach (int[] sz in sizes)
            {
                yield return BeginRt(sz[0], sz[1]);
                yield return WaitFrames(2);
                yield return WaitReal(0.2f);
                bool planVis = BoundsCenter("plan.entry", out _) || ui.planUi.TryGetButtonCenterSafe("entry", out _);
                bool comboVis = BoundsCenter("topbar.combo", out _);
                if (ui.comboBook != null && ui.comboBook.IsOpen) comboVis = true;
                bool tutVis = ui.TutorialObjectiveVisible;
                Component speedComp = R1236Field(ui.topBar, "speedBtn") as Component;
                Component gearComp = R1236Field(ui.topBar, "settingsBtn") as Component;
                RectTransform speedRt = speedComp != null ? speedComp.transform as RectTransform : null;
                RectTransform gearRt = gearComp != null ? gearComp.transform as RectTransform : null;
                Rect sr = default(Rect), pr = default(Rect);
                bool sOk = ui.RectSafe(speedRt, out sr);
                bool pOk = ui.RectSafe(gearRt, out pr);
                bool swap = sOk && pOk && sr.center.x < pr.center.x - 10f * ui.Meta.u && Mathf.Abs(sr.center.y - pr.center.y) < 2f;
                Vector2 resC;
                bool resVis = BoundsCenter("topbar.resources", out resC);
                bool dateVis = BoundsCenter("topbar.date", out _);
                bool btnVis = BoundsCenter("topbar.buttons", out _);
                float offPx = resVis ? Mathf.Abs(resC.x - ui.Meta.W * 0.5f) : -1f;
                float b0 = -1f, b1 = -1f;
                List<KeyValuePair<string, Rect>> bounds = ui.CollectLayoutBounds();
                for (int i = 0; i < bounds.Count; i++)
                {
                    if (bounds[i].Key == "topbar.bar0") b0 = bounds[i].Value.width;
                    if (bounds[i].Key == "topbar.bar1") b1 = bounds[i].Value.width;
                }
                rows.Add(sz[0] + "x" + sz[1] + "," + (planVis ? 1 : 0) + "," + (comboVis ? 1 : 0) + "," + (tutVis ? 1 : 0) + ","
                    + (sOk ? sr.center.x.ToString("0.0", inv) : "") + ","
                    + (pOk ? pr.center.x.ToString("0.0", inv) : "") + ","
                    + (pOk ? pr.center.y.ToString("0.0", inv) : "") + ","
                    + (swap ? 1 : 0) + "," + offPx.ToString("0.0", inv) + ","
                    + b0.ToString("0.0", inv) + "," + b1.ToString("0.0", inv) + ","
                    + (dateVis ? 1 : 0) + "," + (resVis ? 1 : 0) + "," + (btnVis ? 1 : 0));
                Check("r1236 hud " + sz[0] + "x" + sz[1] + " plan/combo/tutorial hidden", !planVis && !comboVis && !tutVis, "plan=" + planVis + " combo=" + comboVis + " tut=" + tutVis);
                Check("r1236 hud " + sz[0] + "x" + sz[1] + " speed left settings gear right", swap && R1236Field(ui.topBar, "pauseBtn") == null, "s=" + (sOk ? sr.center.ToString() : "null") + " g=" + (pOk ? pr.center.ToString() : "null") + " noPause=" + (R1236Field(ui.topBar, "pauseBtn") == null));
                Check("r1236 hud " + sz[0] + "x" + sz[1] + " resources centered", resVis && offPx < ui.Meta.W * 0.06f, "offPx=" + offPx.ToString("0.0") + " W=" + ui.Meta.W);
                Check("r1236 hud " + sz[0] + "x" + sz[1] + " bars readable", b0 > 40f && b1 > 40f, "bar0=" + b0.ToString("0.0") + " bar1=" + b1.ToString("0.0"));
                Check("r1236 hud " + sz[0] + "x" + sz[1] + " date/resources/buttons visible", dateVis && resVis && btnVis, "date=" + dateVis + " res=" + resVis + " btn=" + btnVis);
                allHidden &= !planVis && !comboVis && !tutVis;
                allSwap &= swap;
                allCentered &= resVis && offPx < ui.Meta.W * 0.06f;
                yield return Grab("hud_" + sz[0] + "x" + sz[1] + ".png");
                yield return EndRt();
                yield return WaitReal(0.15f);
            }
            try { File.WriteAllText(Path.Combine(outDir, "hud_resolution_matrix.csv"), string.Join("\n", rows) + "\n", new UTF8Encoding(false)); } catch { }
            Check("r1236 hud all resolutions", allHidden && allSwap && allCentered, "hidden=" + allHidden + " swap=" + allSwap + " centered=" + allCentered);

            // functionality: left button cycles speed; right gear opens settings (pauses sim) and closes restoring speed
            yield return BeginRt(Screen.width, Screen.height);
            yield return WaitFrames(2);
            RectTransform sRt = (R1236Field(ui.topBar, "speedBtn") as Component)?.transform as RectTransform;
            RectTransform gRt = (R1236Field(ui.topBar, "settingsBtn") as Component)?.transform as RectTransform;
            Rect sRect, gRect;
            ui.RectSafe(sRt, out sRect); ui.RectSafe(gRt, out gRect);
            int speed0 = ui.SpeedIndex;
            bool c1 = ClickPx("r1236-speed", ui.SafeToScreen(sRect.center));
            yield return WaitReal(0.25f);
            int speed1 = ui.SpeedIndex;
            Check("r1236 hud speed left cycles", c1 && speed1 != speed0, "from=" + speed0 + " to=" + speed1);
            if (speed1 != 2)
            {
                ClickPx("r1236-speed2", ui.SafeToScreen(sRect.center));
                yield return WaitReal(0.25f);
            }
            int speedBeforeGear = ui.SpeedIndex;
            bool c2 = ClickPx("r1236-gear", ui.SafeToScreen(gRect.center));
            yield return WaitReal(0.5f);
            bool settingsOpen = c2 && OverlayPanels.SettingsVisible && ui.PausedNow && R5TimeControl.Scale == 0f;
            Check("r1236 hud settings gear opens settings and pauses", settingsOpen, "clicked=" + c2 + " vis=" + OverlayPanels.SettingsVisible + " paused=" + ui.PausedNow + " idx=" + ui.SpeedIndex);
            if (settingsOpen) { ui.HandleBack(); yield return WaitReal(0.4f); }
            bool resumed = !OverlayPanels.SettingsVisible && !ui.PausedNow && ui.SpeedIndex == speedBeforeGear;
            Check("r1236 hud settings close restores prior speed", resumed, "vis=" + OverlayPanels.SettingsVisible + " paused=" + ui.PausedNow + " idx=" + ui.SpeedIndex + " want=" + speedBeforeGear);
            yield return EndRt();
            ui.touch.InjectMode = false;
        }

        private static string R1236Arg(string key)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
            return null;
        }

        // 从主菜单新游戏进入序章，测量面部首次可见到首次眨眼；-r123blinklog 写逐次记录
        private IEnumerator RunR1236Blink()
        {
            string mode = R1236Arg("-r1236blinkmode") ?? "idle";
            f9Report.Clear(); f9Shots.Clear();
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1236 blink menu", ctrl != null);
            if (ctrl == null) yield break;
            yield return WaitReal(1.0f);
            object b1 = F9CallRet(ctrl, "ButtonRef", 1);
            Button newBtn = b1 != null ? F9Prop(b1, "Button") as Button : null;
            bool clickedPx = newBtn != null && F9ClickButton(newBtn, "menu-newgame");
            if (!clickedPx) F9Call(ctrl, "ClickButton", 1);
            yield return WaitReal(0.7f);
            if (SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9BoolProp(ctrl, "PanelOpen"))
            {
                F9Call(ctrl, "ConfirmNewGame");
                yield return WaitReal(0.3f);
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "Prologue", 30f);
            yield return F9Wait(() => F9PrologueDir() != null, 10f);
            object dir = F9PrologueDir();
            Check("r1236 blink reaches prologue", dir != null);
            if (dir == null) yield break;
            string recDir = R1236Arg("-r1236blinkrec");
            if (!string.IsNullOrEmpty(recDir)) { R123FrameRecorder.Begin(recDir, 30, 82, 32f); R123FrameRecorder.Mark("prologue_start"); }
            yield return F9Wait(() => F9Line(dir) == "call", 12f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "call2", 6f);
            yield return WaitReal(0.4f);
            yield return F9AdvanceOutOfLine(dir);
            yield return F9Wait(() => F9Line(dir) == "awake" && F9Fully(dir), 12f);
            float t0 = Time.unscaledTime;
            yield return WaitReal(0.15f);
            int eyeAwake = Convert.ToInt32(F9Prop(dir, "DebugEyeMode") ?? 0);
            Check("r1242 blink eyes open entrance", eyeAwake == 0, "eyeAwake=" + eyeAwake + " cg=" + F9Cg(dir) + " line=" + F9Line(dir));
            int clicks = 0;
            float advAt = 0f;
            float interval = mode == "rapid" ? 0.22f : (mode == "normal" ? 2.2f : (mode == "dialog" ? 0.6f : 999f));
            bool stopAtFirst = mode != "dialog";
            // 逐帧记录眼型/阶段/计时（帧序、帧时长、对白联动证据）
            var rows = new List<string> { "frame,time,line,cg,eye_mode,blink_stage,blink_count,next_blink_at,mouth_switches,clicks,phase" };
            int resetsBeforeFirst = 0;
            float firstNext = -1f;
            int seenStagesMask = 0;
            string seqForFirstBlink = "";
            int lastCount = 0;
            string currentSeq = "";
            bool closedSeen = false;
            int[] stageFrames = new int[4];
            int eyeMapBad = 0;
            int clicksFirst5 = 0;
            yield return null;
            float loopDur = mode == "dialog" ? 7f : 14f;
            while (Time.unscaledTime - t0 < loopDur)
            {
                int bc = F9IntProp(dir, "BlinkCount");
                int stage = Convert.ToInt32(F9Prop(dir, "DebugBlinkStage") ?? 0);
                float nb = F9Prop(dir, "DebugNextBlinkAt") is float nbf ? nbf : -1f;
                int eye = Convert.ToInt32(F9Prop(dir, "DebugEyeMode") ?? 0);
                if (stage >= 1 && stage <= 3) stageFrames[stage]++;
                if (stage == 2 && eye != 2) eyeMapBad++;
                if ((stage == 1 || stage == 3) && eye != 1) eyeMapBad++;
                if (bc == 0)
                {
                    if (firstNext < 0f && nb > 0f && F9BoolProp(dir, "AutoBlink")) firstNext = nb;
                    else if (firstNext > 0f && Mathf.Abs(nb - firstNext) > 0.01f) resetsBeforeFirst++;
                }
                if (bc != lastCount)
                {
                    if (bc == 1 && currentSeq.Length == 0) seqForFirstBlink = currentSeq;
                    lastCount = bc;
                    currentSeq = "";
                }
                if (stage >= 1)
                {
                    if (currentSeq.Length == 0 || currentSeq[currentSeq.Length - 1] - '0' != stage)
                    {
                        currentSeq += stage.ToString();
                        seenStagesMask |= 1 << stage;
                    }
                    if (stage == 2) closedSeen = true;
                    if (bc == 1) seqForFirstBlink = currentSeq;
                }
                if (stage == 0 && currentSeq.Length > 0 && currentSeq[currentSeq.Length - 1] != '0')
                {
                    currentSeq += "0";
                    if (bc == 1) seqForFirstBlink = currentSeq;
                }
                rows.Add(Time.frameCount + "," + (Time.unscaledTime - t0).ToString("0.000", CultureInfo.InvariantCulture) + ","
                    + CsvField(F9Line(dir)) + "," + F9Cg(dir) + "," + eye + "," + stage + "," + bc + ","
                    + nb.ToString("0.000", CultureInfo.InvariantCulture) + "," + F9IntProp(dir, "MouthSwitchCount") + "," + clicks + "," + Convert.ToString(F9Prop(dir, "Phase")));
                if (bc > 0 && stopAtFirst) break;
                if (interval < 900f && Time.unscaledTime >= advAt)
                {
                    advAt = Time.unscaledTime + interval;
                    F9Advance(dir);
                    clicks++;
                    if (Time.unscaledTime - t0 <= 5f) clicksFirst5++;
                }
                yield return null;
            }
            // 记录首个眨眼完整帧序（含眨完闭→睁）直到 blinkStage 归零
            if (F9IntProp(dir, "BlinkCount") > 0)
            {
                for (int k = 0; k < 90; k++)
                {
                    int stage = Convert.ToInt32(F9Prop(dir, "DebugBlinkStage") ?? 0);
                    int bc = F9IntProp(dir, "BlinkCount");
                    int eye = Convert.ToInt32(F9Prop(dir, "DebugEyeMode") ?? 0);
                    float nb2 = F9Prop(dir, "DebugNextBlinkAt") is float nbf ? nbf : -1f;
                    if (stage >= 1 && stage <= 3) stageFrames[stage]++;
                    if (stage == 2 && eye != 2) eyeMapBad++;
                    if ((stage == 1 || stage == 3) && eye != 1) eyeMapBad++;
                    if (stage >= 1 && currentSeq.Length == 0 || (stage >= 1 && currentSeq[currentSeq.Length - 1] - '0' != stage))
                    {
                        currentSeq += stage.ToString();
                        seenStagesMask |= 1 << stage;
                        if (bc == 1) seqForFirstBlink = currentSeq;
                    }
                    if (stage == 0 && currentSeq.Length > 0 && currentSeq[currentSeq.Length - 1] != '0')
                    {
                        currentSeq += "0";
                        if (bc == 1) seqForFirstBlink = currentSeq;
                    }
                    if (stage == 2) closedSeen = true;
                    rows.Add(Time.frameCount + "," + (Time.unscaledTime - t0).ToString("0.000", CultureInfo.InvariantCulture) + ","
                        + CsvField(F9Line(dir)) + "," + F9Cg(dir) + "," + eye + "," + stage + "," + bc + ","
                        + nb2.ToString("0.000", CultureInfo.InvariantCulture) + "," + F9IntProp(dir, "MouthSwitchCount") + "," + clicks + "," + Convert.ToString(F9Prop(dir, "Phase")));
                    if (stage == 0 && currentSeq.Length > 0) break;
                    yield return null;
                }
            }
            float firstBlink = F9Prop(dir, "FirstBlinkAt") is float fb ? fb : -1f;
            int cnt = F9IntProp(dir, "BlinkCount");
            if (mode == "idle")
            {
                float w = Time.unscaledTime;
                string secondSeq = "";
                while (Time.unscaledTime - w < 9f && F9IntProp(dir, "BlinkCount") < 2) yield return null;
                while (Time.unscaledTime - w < 10f)
                {
                    int stage = Convert.ToInt32(F9Prop(dir, "DebugBlinkStage") ?? 0);
                    if (stage >= 1 && (secondSeq.Length == 0 || secondSeq[secondSeq.Length - 1] - '0' != stage)) secondSeq += stage.ToString();
                    if (F9IntProp(dir, "BlinkCount") >= 2 && stage == 0 && secondSeq.Length > 0) break;
                    yield return null;
                }
                Check("r1236 blink idle second blink sequence", secondSeq.Contains("1") && secondSeq.Contains("2") && secondSeq.Contains("3"),
                    "secondSeq=" + secondSeq + " count=" + F9IntProp(dir, "BlinkCount"));
            }
            try { File.WriteAllText(Path.Combine(outDir, "blink_frames_" + mode + ".csv"), string.Join("\n", rows.ToArray()) + "\n", new UTF8Encoding(false)); } catch { }
            float total = Time.unscaledTime - t0;
            Check("r1236 blink mode=" + mode + " first=" + firstBlink.ToString("0.00") + "s count=" + F9IntProp(dir, "BlinkCount") + " clicks=" + clicks,
                cnt > 0 && firstBlink >= 0f && firstBlink <= 5.0f,
                "firstBlinkAt=" + firstBlink.ToString("0.00") + " count=" + F9IntProp(dir, "BlinkCount") + " clicks=" + clicks + " total=" + total.ToString("0.0") + " line=" + F9Line(dir) + " cg=" + F9Cg(dir));
            Check("r1236 blink mode=" + mode + " frame order half-closed-half", seqForFirstBlink == "1230" && closedSeen && stageFrames[1] > 0 && stageFrames[2] > 0 && stageFrames[3] > 0,
                "seq=" + seqForFirstBlink + " closedSeen=" + closedSeen + " mask=" + seenStagesMask + " frames=" + stageFrames[1] + "/" + stageFrames[2] + "/" + stageFrames[3]);
            Check("r1242 blink mode=" + mode + " eye mode follows blink stage", eyeMapBad == 0, "eyeMapBad=" + eyeMapBad + " entrance=" + eyeAwake);
            Check("r1241 blink mode=" + mode + " dialogue does not reset timer", resetsBeforeFirst == 0,
                "resets=" + resetsBeforeFirst + " firstNext=" + firstNext.ToString("0.000", CultureInfo.InvariantCulture) + " clicks=" + clicks + " mouth=" + F9IntProp(dir, "MouthSwitchCount"));
            if (mode == "dialog")
                Check("r1242 blink dialog advances 3 lines within 5s without delaying blink", clicksFirst5 >= 3 && clicks >= 3 && firstBlink >= 0f && firstBlink <= 5f && cnt > 0 && eyeMapBad == 0,
                    "clicksFirst5=" + clicksFirst5 + " clicks=" + clicks + " firstBlink=" + firstBlink.ToString("0.00") + " count=" + cnt + " seq=" + seqForFirstBlink + " mouth=" + F9IntProp(dir, "MouthSwitchCount"));
            else if (mode != "idle")
                Check("r1242 blink mode=" + mode + " dialogue clicks during observe", clicks >= 1, "clicks=" + clicks);
            float hold = 0f;
            float.TryParse(R1236Arg("-r1236blinkhold") ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture, out hold);
            if (hold > 0.5f)
            {
                float h0 = Time.unscaledTime;
                float nextClick = h0 + 3.0f;
                int hClicks = 0;
                while (Time.unscaledTime - h0 < hold)
                {
                    if (Time.unscaledTime >= nextClick)
                    {
                        nextClick = Time.unscaledTime + 3.0f;
                        if (F9IsChoice(dir))
                        {
                            if (F9ChoiceVisible(dir)) { F9Choose(dir, 0); hClicks++; }
                        }
                        else { F9Advance(dir); hClicks++; }
                    }
                    yield return null;
                }
                Debug.Log("[R1236Blink] hold=" + hold.ToString("0.0") + " clicks=" + hClicks + " blinks=" + F9IntProp(dir, "BlinkCount") + " line=" + F9Line(dir));
            }
            if (!string.IsNullOrEmpty(recDir))
            {
                R123FrameRecorder.Mark("blink_done");
                yield return WaitReal(0.25f);
                R123FrameRecorder.Stop();
                yield return WaitReal(0.25f);
            }
            Debug.Log("[R1236Blink] mode=" + mode + " firstBlinkAt=" + firstBlink.ToString("0.00") + " count=" + F9IntProp(dir, "BlinkCount") + " clicks=" + clicks);
        }
    }
}
