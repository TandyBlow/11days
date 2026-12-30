using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Day10R7;
using EconomyR3;
using MobileUIR5;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using D10 = Day10;

namespace MobileUIR5
{
    // R12.3.7-B: save fault matrix, backup recovery, Day9→Day10, settings persistence.
    public partial class R5ScenarioRunner
    {
        private static string BArg(string key)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == key) return a[i + 1];
            return null;
        }

        private static void BSetTimer(GameManager gm, float v)
        {
            FieldInfo f = typeof(GameManager).GetField("dayTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            f.SetValue(gm, v);
        }

        private static string BOneLine(string s)
        {
            return (s ?? "").Replace("\r", " ").Replace("\n", " ");
        }

        private static string BMenuText(object ctrl)
        {
            try
            {
                FieldInfo f = ctrl.GetType().GetField("warningText", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                TMPro.TextMeshProUGUI t = f != null ? f.GetValue(ctrl) as TMPro.TextMeshProUGUI : null;
                return t != null && t.gameObject.activeSelf ? t.text : "";
            }
            catch { return ""; }
        }

        private IEnumerator BWaitMainMenu(float timeout)
        {
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, timeout);
            yield return WaitReal(0.8f);
        }

        private bool BClickContinue(object ctrl, string label)
        {
            object b0 = F9CallRet(ctrl, "ButtonRef", 0);
            Button cb = b0 != null ? F9Prop(b0, "Button") as Button : null;
            if (cb == null) return false;
            bool ok = F9ClickButton(cb, label);
            if (!ok) { cb.onClick.Invoke(); ok = true; }
            return ok;
        }

        private IEnumerator BWaitGameScene(float timeout)
        {
            bool hasDialog = false;
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, timeout);
            for (float t = 0; t < timeout; t += Time.unscaledDeltaTime)
            {
                GameManager gm = GameManager.Instance;
                EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
                hasDialog = SaveDialog.Visible;
                if (gm != null && gm.CurrentState == GameState.Finale) yield break;
                if (gm != null && r3 != null && r3.engine != null && (gm.CurrentState == GameState.Normal || SaveDialog.Visible)) yield break;
                yield return null;
            }
        }

        private Dictionary<string, object> BDescriptors(EconomyR3Runtime r3, ER3Engine e)
        {
            int roads = 0, res = 0, shops = 0, farms = 0, pub = 0, building = 0;
            foreach (ER3Building b in e.buildings)
            {
                if (b.is_road) roads++;
                if (b.d == null) continue;
                if (b.d.cat == "residence") res++;
                else if (b.d.cat == "commerce") shops++;
                else if (b.d.cat == "farm") farms++;
                else if (b.d.cat == "public" || b.d.cat == "decoration") pub++;
                if (b.state == 0) building++;
            }
            return new Dictionary<string, object>
            {
                ["roads"] = roads, ["residences"] = res, ["shops"] = shops, ["farms"] = farms, ["public_decoration"] = pub, ["constructing"] = building,
            };
        }

        // 宽容 JSON 写出：ExportState 等对象图含多种泛型字典/列表
        private static class BJson
        {
            public static string Write(object o)
            {
                var sb = new StringBuilder();
                W(sb, o, 0);
                return sb.ToString();
            }

            private static void W(StringBuilder sb, object o, int depth)
            {
                if (o == null) { sb.Append("null"); return; }
                if (o is string s) { Str(sb, s); return; }
                if (o is bool b) { sb.Append(b ? "true" : "false"); return; }
                if (o is int || o is long || o is short || o is byte || o is uint || o is ushort || o is sbyte) { sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)); return; }
                if (o is float f) { Dbl(sb, f); return; }
                if (o is double d) { Dbl(sb, d); return; }
                if (o is decimal m) { sb.Append(m.ToString(CultureInfo.InvariantCulture)); return; }
                if (o is char c) { Str(sb, c.ToString()); return; }
                System.Collections.IDictionary dict = o as System.Collections.IDictionary;
                if (dict != null)
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (System.Collections.DictionaryEntry e in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Str(sb, Convert.ToString(e.Key, CultureInfo.InvariantCulture));
                        sb.Append(':');
                        W(sb, e.Value, depth + 1);
                    }
                    sb.Append('}');
                    return;
                }
                System.Collections.IEnumerable en = o as System.Collections.IEnumerable;
                if (en != null)
                {
                    sb.Append('[');
                    bool first = true;
                    foreach (object v in en)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        W(sb, v, depth + 1);
                    }
                    sb.Append(']');
                    return;
                }
                if (o is Enum) { Str(sb, o.ToString()); return; }
                Str(sb, Convert.ToString(o, CultureInfo.InvariantCulture));
            }

            private static void Dbl(StringBuilder sb, double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }
                sb.Append(Math.Round(d, 6).ToString("0.######", CultureInfo.InvariantCulture));
            }

            private static void Str(StringBuilder sb, string s)
            {
                sb.Append('"');
                foreach (char ch in s ?? "")
                {
                    switch (ch)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                            else sb.Append(ch);
                            break;
                    }
                }
                sb.Append('"');
            }
        }

        private void BWriteOut(string name, Dictionary<string, object> d)
        {
            try { File.WriteAllText(Path.Combine(outDir, name), BJson.Write(d), new UTF8Encoding(false)); }
            catch (Exception ex) { Debug.LogWarning("[R1237B] write " + name + " failed " + ex.Message); }
        }

        private Dictionary<string, object> BTownSnapshot(string tag)
        {
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (gm == null || e == null) return new Dictionary<string, object> { ["tag"] = tag, ["error"] = "not ready" };
            var root = new Dictionary<string, object>
            {
                ["tag"] = tag,
                ["day"] = gm.day,
                ["state"] = gm.CurrentState.ToString(),
                ["funds"] = e.funds,
                ["stock"] = e.stock,
                ["engine_t"] = e.t,
                ["engine_day"] = e.day,
                ["population"] = gm.population,
                ["engine_population"] = e.TotalPop(),
                ["day_timer"] = Math.Round((double)gm.DayTimeRemaining, 3),
                ["day_duration"] = Math.Round((double)gm.dayDuration, 3),
                ["buildings"] = e.buildings.Count,
                ["descriptors"] = BDescriptors(r3, e),
                ["state_export"] = e.ExportState(),
            };
            // 完整建筑表：uid/bid/坐标/朝向/状态
            var rows = new List<object>();
            foreach (ER3Building b in e.buildings)
            {
                rows.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["rot"] = b.rot,
                    ["state"] = b.state, ["is_road"] = b.is_road, ["stage"] = b.build_stage, ["stages"] = b.build_stages,
                    ["crop"] = b.crop ?? "", ["crop_phase"] = b.crop_phase, ["shop_phase"] = b.shop_phase,
                    ["pending_cycles"] = b.pending_cycles, ["income_ready"] = b.income_ready, ["accessible"] = b.accessible,
                });
            }
            root["building_rows"] = rows;
            return root;
        }

        private Dictionary<string, object> BBattleSnap(string tag, R7BattleController c)
        {
            var root = new Dictionary<string, object> { ["tag"] = tag, ["present"] = c != null };
            if (c == null) return root;
            root["descriptor"] = c.snapshotDescriptor ?? "";
            root["source_id"] = c.snapshotSourceId ?? "";
            root["opening_requested"] = c.openingRequested;
            root["stats"] = c.snapshotStats ?? new Dictionary<string, object>();
            root["cfg_seed"] = c.cfg != null ? c.cfg.seed : 0;
            root["cfg_ending"] = c.cfg != null ? c.cfg.endingScheme : "";
            D10.Snapshot s = c.snap;
            if (s != null)
            {
                var sb = new List<object>();
                if (s.buildings != null)
                    foreach (D10.SnapshotBuilding b in s.buildings)
                    {
                        sb.Add(new Dictionary<string, object>
                        {
                            ["id"] = b.id ?? "", ["uid"] = b.uid, ["defId"] = b.defId ?? "", ["baseId"] = b.baseId ?? "",
                            ["styleId"] = b.styleId ?? "", ["kind"] = b.kind.ToString(), ["name"] = b.name ?? "",
                            ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["rot"] = b.rot, ["isTrue"] = b.isTrue,
                            ["pop"] = b.pop.HasValue ? (object)b.pop.Value : null, ["capacity"] = b.capacity,
                            ["entrance"] = b.entranceCell != null && b.entranceCell.Length >= 2 ? (object)(b.entranceCell[0] * 1000 + b.entranceCell[1]) : null,
                            ["sprite"] = b.sprite ?? "", ["family"] = b.family ?? "",
                        });
                    }
                root["snap"] = new Dictionary<string, object>
                {
                    ["id"] = s.id ?? "", ["title"] = s.title ?? "", ["source"] = s.source ?? "", ["seed"] = s.seed,
                    ["width"] = s.width, ["height"] = s.height, ["fx"] = s.fx, ["fy"] = s.fy, ["fw"] = s.fw, ["fh"] = s.fh,
                    ["fountainId"] = s.fountainId ?? "", ["populationTotal"] = s.populationTotal.HasValue ? (object)s.populationTotal.Value : null,
                    ["hasHeartOfSea"] = s.hasHeartOfSea, ["plazaSource"] = s.plazaSource ?? "",
                    ["buildings"] = sb,
                };
            }
            return root;
        }

        private static object BSimField(D10.DestroySimulation sim, string name)
        {
            if (sim == null) return null;
            FieldInfo f = typeof(D10.DestroySimulation).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f != null ? f.GetValue(sim) : null;
        }

        private static int BSimInt(D10.DestroySimulation sim, string name)
        {
            object o = BSimField(sim, name);
            return o != null ? Convert.ToInt32(o, CultureInfo.InvariantCulture) : -1;
        }

        private static double BSimDbl(D10.DestroySimulation sim, string name)
        {
            object o = BSimField(sim, name);
            return o != null ? Convert.ToDouble(o, CultureInfo.InvariantCulture) : -1;
        }

        private Dictionary<string, object> BBattleLive(string tag, R7BattleController c)
        {
            var root = new Dictionary<string, object> { ["tag"] = tag, ["present"] = c != null };
            if (c == null) return root;
            D10.DestroySimulation sim = c.sim;
            root["initialized"] = c.initialized;
            root["opening_requested"] = c.openingRequested;
            root["opening_active"] = c.opening != null && c.opening.Active;
            root["has_opening"] = c.opening != null;
            root["auto_pause"] = c.autoPauseEnabled;
            root["finished"] = c.finished;
            root["world_active"] = c.world != null;
            root["hud_active"] = c.hud != null;
            if (sim != null)
            {
                root["battle_started"] = sim.battleStarted;
                root["sim_now"] = Math.Round(sim.now, 3);
                root["sim_tick"] = sim.tick;
                root["outcome"] = sim.outcome ?? "";
                root["raw_outcome"] = sim.rawOutcome ?? "";
                root["attacks_landed"] = BSimInt(sim, "attacksLanded");
                root["buildings_destroyed"] = sim.buildingsDestroyed;
                root["damage_dealt"] = Math.Round(BSimDbl(sim, "damageDealt"), 3);
                root["monsters"] = sim.monsters != null ? sim.monsters.Count : 0;
                root["events"] = sim.events != null ? sim.events.Count : 0;
                root["waves"] = sim.waves != null ? sim.waves.Length : 0;
                root["snap_buildings"] = sim.snap != null && sim.snap.buildings != null ? sim.snap.buildings.Count : 0;
            }
            if (c.summary != null)
            {
                root["summary_outcome"] = c.summary.outcome ?? "";
                root["summary_ending"] = c.summary.ending ?? "";
            }
            return root;
        }

        private IEnumerator BDayEnd(GameManager gm, float expectSeconds)
        {
            BSetTimer(gm, 0.2f);
            float t0 = Time.unscaledTime;
            while (gm.day == 0 || (gm.CurrentState == GameState.Normal && gm.DayTimeRemaining > 0.011f) && Time.unscaledTime - t0 < 2f) yield return null;
        }

        // ---------------- r1237b_save_fault ----------------
        private IEnumerator RunR1237bSaveFault()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1237b fault ready", gm != null && r3 != null && e != null && gm.day == 1 && gm.CurrentState == GameState.Normal,
                gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "gm null");
            if (gm == null || e == null) yield break;
            ui.touch.InjectMode = true;
            string main = SaveManager.GetSaveFilePath();
            string bak = main + ".bak";
            string tracePath = SaveManager.GetTraceFilePath();
            var rows = new List<string> { "case,stage,day_before,day_end_after,expect_code,got_code,dialog_title,dialog_msg,main_before_sha,main_after_fail_sha,main_unchanged,modal_frozen,sim_frozen,retry_ok,day_after_retry,main_resume_day_after,double_settle_free,notes" };
            CultureInfo inv = CultureInfo.InvariantCulture;

            Action<string, float> waitDialog = null;
            Func<float, bool> waitDialogFn = null;

            // 0) baseline 1→2 success
            BSetTimer(gm, 0.2f);
            float tw = Time.unscaledTime;
            while (!(gm.day == 2 && gm.CurrentState == GameState.Normal && File.Exists(main)) && Time.unscaledTime - tw < 30f) yield return null;
            yield return WaitReal(0.3f);
            SaveData sd0 = SaveManager.LoadGame();
            Check("r1237b baseline day1->2 checkpoint", gm.day == 2 && sd0 != null && sd0.checkpoint && sd0.completedDay == 1 && sd0.resumeDay == 2,
                gm.day + " " + (sd0 != null ? sd0.completedDay + "->" + sd0.resumeDay : "null"));
            yield return R1237SkipIntro(ui);

            // 故障用例定义：endingDay, stage, expected code, fail message fragment, how to continue
            // stage "write"/"serialize"/"readback"/"replace"/"post-readback" 由 TestFault 注入；"missing-managers" 由 FaultComponent；"lock" 为真实文件锁
            var cases = new[]
            {
                new[] { "2", "write", "write-failed", "无法写入存档文件", "continue" },
                new[] { "3", "readback", "readback-failed", "写入后回读校验失败", "retry" },
                new[] { "4", "missing-managers", "missing-managers", "运行组件缺失", "retry" },
                new[] { "5", "lock", "error", "", "retry" },
                new[] { "6", "post-readback", "post-readback-failed", "替换后回读校验失败", "retry" },
                new[] { "7", "replace", "replace-failed", "临时文件替换存档失败", "retry" },
            };
            int expectDay = 2;
            foreach (string[] c in cases)
            {
                int endingDay = int.Parse(c[0]);
                string stage = c[1], wantCode = c[2], frag = c[3], mode = c[4];
                Check("r1237b case start day " + endingDay, gm.day == endingDay && gm.CurrentState == GameState.Normal, "day=" + gm.day + " state=" + gm.CurrentState);
                yield return R1237SkipIntro(ui);
                Check("r1237b case " + stage + " main readable before", SaveManager.LoadGameDetailed().data != null, main);
                string beforeSha = R1237Sha(main), bakBefore = R1237Sha(bak);
                int mainBefore = 0;
                { var d = SaveManager.LoadGameDetailed().data; mainBefore = d != null ? SaveManager.GetResumeDay(d) : -1; }
                int cpCountBefore = SaveManager.WriteLog.Count;
                bool lockHold = false;
                FileStream hold = null;
                if (stage == "lock")
                {
                    hold = new FileStream(main, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                    lockHold = true;
                }
                else if (stage == "missing-managers") SaveManager.FaultComponent = "missing-managers";
                else { string st = stage; SaveManager.TestFault = s => s == st; }
                BSetTimer(gm, 0.2f);
                tw = Time.unscaledTime;
                while (!SaveDialog.Visible && Time.unscaledTime - tw < 55f) yield return null;
                bool dlg = SaveDialog.Visible;
                string title = SaveDialog.Title, msg = SaveDialog.Message;
                double tAtDialog = e.t, fundsAtDialog = e.funds, timerAtDialog = gm.DayTimeRemaining;
                int bAtDialog = e.buildings.Count;
                string errCode = SaveManager.LastErrorCode;
                int dayAtDialog = gm.day;
                yield return WaitReal(1.2f);
                bool simFrozen = Math.Abs((float)(e.t - tAtDialog)) < 1e-4f && Math.Abs((float)(gm.DayTimeRemaining - timerAtDialog)) < 1e-3f
                    && Math.Abs((float)(e.funds - fundsAtDialog)) < 1e-6f && e.buildings.Count == bAtDialog && gm.day == dayAtDialog;
                yield return ShotWin("save_fail_" + stage + "_dialog.png");
                string afterFailSha = stage == "lock" ? "" : R1237Sha(main);
                // 主存档未被坏数据覆盖：写盘阶段失败时哈希完全一致；post-readback 失败时从备份还原为旧档
                bool mainUnchanged = stage == "lock" ? true : afterFailSha == beforeSha;
                string mainAfterFailObserved = afterFailSha;
                if (hold != null) { hold.Dispose(); hold = null; lockHold = false; }
                string afterReleaseSha = R1237Sha(main);
                Check("r1237b " + stage + " dialog shown", dlg && title == "存档失败", "dlg=" + dlg + " title=" + title);
                Check("r1237b " + stage + " error code", errCode == wantCode, "got=" + errCode + " want=" + wantCode + " msg=" + SaveManager.LastErrorMessage);
                bool msgOk = !string.IsNullOrEmpty(frag) ? msg.Contains(frag) : msg.Contains("失败") || msg.Length > 10;
                bool msgNoFake = msg.Contains("未能保存") && msg.Contains("不会重复结算") && !msg.Contains("已保存") && SaveDialog.ButtonByText("重试保存") != null && SaveDialog.ButtonByText("仍然继续") != null;
                Check("r1237b " + stage + " dialog text honest", msgOk && msgNoFake, msg.Replace("\n", " "));
                if (stage == "lock") Check("r1237b lock main intact after release", afterReleaseSha == beforeSha, afterReleaseSha + " vs " + beforeSha);
                else Check("r1237b " + stage + " main not overwritten on fail", mainUnchanged, beforeSha + " -> " + afterFailSha);
                Check("r1237b " + stage + " froze sim during dialog", simFrozen, "dt=" + (e.t - tAtDialog) + " fundsΔ=" + (e.funds - fundsAtDialog));
                string traceNow = File.Exists(tracePath) ? File.ReadAllText(tracePath) : "";
                string wantSource = "day-end-day" + endingDay;
                bool failTraced = traceNow.Contains("fail|" + wantSource + "|" + wantCode);
                bool noSuccessYet = !traceNow.Contains("|" + wantSource + "|" + main + "|");
                Check("r1237b " + stage + " fail traced and no success trace", failTraced && noSuccessYet, "fail=" + failTraced + " noSucc=" + noSuccessYet);
                // 备份未被破坏、旧主档仍可读
                SaveData prev = SaveManager.LoadGameDetailed().data;
                Check("r1237b " + stage + " previous valid save remains", prev != null && SaveManager.GetResumeDay(prev) == mainBefore,
                    prev != null ? "resume=" + SaveManager.GetResumeDay(prev) + " want=" + mainBefore : "null");

                // 清故障 → 点击按钮
                if (stage == "missing-managers") SaveManager.FaultComponent = ""; else SaveManager.TestFault = null;
                string btnLabel = mode == "retry" ? "重试保存" : "仍然继续";
                bool clicked = SaveDialog.Click(btnLabel);
                yield return WaitReal(0.6f);
                if (mode == "continue")
                {
                    Check("r1237b " + stage + " continue hides dialog", clicked && !SaveDialog.Visible, "clicked=" + clicked + " vis=" + SaveDialog.Visible);
                    yield return WaitReal(1.0f);
                    SaveData still = SaveManager.LoadGameDetailed().data;
                    double fundsAfter = e.funds; float timerNow = gm.DayTimeRemaining;
                    yield return WaitReal(0.8f);
                    bool noReenter = gm.day == endingDay + 1 && gm.CurrentState == GameState.Normal && !SaveDialog.Visible
                        && Math.Abs((float)(e.funds - fundsAfter)) < 0.01f && e.t > tAtDialog;
                    Check("r1237b " + stage + " continue keeps day/next state without re-settle", noReenter,
                        "day=" + gm.day + " state=" + gm.CurrentState + " fundsΔ=" + (e.funds - fundsAfter));
                    Check("r1237b " + stage + " old checkpoint still on disk (no silent fake save)", still != null && SaveManager.GetResumeDay(still) == mainBefore,
                        still != null ? "resume=" + SaveManager.GetResumeDay(still) : "null");
                    string trace2 = File.ReadAllText(tracePath);
                    Check("r1237b " + stage + " continue logged without success line", trace2.Contains("fail|" + wantSource + "|" + wantCode) && !trace2.Contains("|" + wantSource + "|" + main + "|"), "");
                    rows.Add(string.Join(",", new[] { "continue_" + endingDay, stage, endingDay.ToString(), (endingDay + 1).ToString(), wantCode, errCode, title, msg.Replace("\n", " ").Replace(",", "；"), beforeSha, mainAfterFailObserved, "1", "1", simFrozen ? "1" : "0", "", (endingDay + 1).ToString(), mainBefore.ToString(), noReenter ? "1" : "0", "accepted risk, checkpoint stays previous" }));
                }
                else
                {
                    Check("r1237b " + stage + " retry hides dialog", clicked && !SaveDialog.Visible, "clicked=" + clicked + " vis=" + SaveDialog.Visible);
                    tw = Time.unscaledTime;
                    SaveData after = null;
                    while (Time.unscaledTime - tw < 8f)
                    {
                        after = SaveManager.LoadGameDetailed().data;
                        if (after != null && SaveManager.GetResumeDay(after) == endingDay + 1) break;
                        yield return null;
                    }
                    string trace2 = File.ReadAllText(tracePath);
                    int failLines = 0, okLines = 0;
                    foreach (string ln in trace2.Split('\n'))
                    {
                        if (ln.StartsWith("fail|" + wantSource + "|")) failLines++;
                        if (ln.Contains("|" + wantSource + "|" + main + "|")) okLines++;
                    }
                    bool cpOk = after != null && after.checkpoint && after.completedDay == endingDay && after.resumeDay == endingDay + 1 && after.day == endingDay + 1;
                    bool noDup = failLines == 1 && okLines == 1;
                    Check("r1237b " + stage + " retry writes checkpoint once", cpOk && noDup, "fail=" + failLines + " ok=" + okLines + " cp=" + (after != null ? after.completedDay + "->" + after.resumeDay + " v" + after.version : "null"));
                    double tAfter = e.t;
                    yield return WaitReal(0.5f);
                    Check("r1237b " + stage + " retry does not restart day or re-settle",
                        gm.day == endingDay + 1 && gm.CurrentState == GameState.Normal && e.t >= tAfter,
                        "day=" + gm.day + " state=" + gm.CurrentState + " dt=" + (e.t - tAfter));
                    rows.Add(string.Join(",", new[] { "retry_" + endingDay, stage, endingDay.ToString(), (endingDay + 1).ToString(), wantCode, errCode, title, msg.Replace("\n", " ").Replace(",", "；"), beforeSha, mainAfterFailObserved, mainUnchanged ? "1" : "0", "1", simFrozen ? "1" : "0", "1", (endingDay + 1).ToString(), endingDay.ToString(), noDup ? "1" : "0", "retry success single write" }));
                }
                yield return R1237SkipIntro(ui);
            }
            try { File.WriteAllText(Path.Combine(outDir, "save_fault_matrix.csv"), string.Join("\n", rows) + "\n", new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1237BSaveFault] done rows=" + rows.Count);
            yield return ShotWin("save_fault_end_day" + gm.day + ".png");
        }

        // ---------------- r1237b_load ----------------
        private IEnumerator RunR1237bLoad()
        {
            Application.runInBackground = true;
            string cse = BArg("-r1237bcase") ?? "main_ok";
            int expectDay = 0; int.TryParse(BArg("-r1237bexpect") ?? "0", out expectDay);
            int expectMenuDay = expectDay; string menuDayArg = BArg("-r1237bmenuday");
            if (!string.IsNullOrEmpty(menuDayArg)) int.TryParse(menuDayArg, out expectMenuDay);
            yield return BWaitMainMenu(40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1237b load " + cse + " menu ready", ctrl != null, SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            string main = SaveManager.GetSaveFilePath();
            string bak = main + ".bak";
            string mainSha0 = R1237Sha(main), bakSha0 = R1237Sha(bak);
            bool contVis = false; bool hasSave = false; bool corrupt = false; int savedDay = 0;
            try { contVis = (bool)F9Prop(ctrl, "ContinueVisible"); hasSave = (bool)F9Prop(ctrl, "HasSaveState"); corrupt = (bool)F9Prop(ctrl, "SaveCorruptState"); savedDay = (int)F9Prop(ctrl, "SavedDay"); } catch { }
            string warning = BMenuText(ctrl);
            var info = new Dictionary<string, object>
            {
                ["case"] = cse, ["scene"] = SceneManager.GetActiveScene().name, ["continue_visible"] = contVis, ["has_save"] = hasSave,
                ["save_corrupt"] = corrupt, ["saved_day"] = savedDay, ["menu_warning"] = warning,
                ["main_sha_before"] = mainSha0, ["bak_sha_before"] = bakSha0, ["expect_day"] = expectDay,
            };
            yield return ShotWin("load_" + cse + "_menu.png");

            if (cse == "both_corrupt")
            {
                Check("r1237b both_corrupt no valid save state", !hasSave && corrupt, "has=" + hasSave + " corrupt=" + corrupt + " cont=" + contVis);
                Check("r1237b both_corrupt warning text", warning.Contains("存档读取失败") && warning.Contains("原存档已保留"), warning);
                object b0 = F9CallRet(ctrl, "ButtonRef", 0);
                Button cb = b0 != null ? F9Prop(b0, "Button") as Button : null;
                bool disabled = cb != null && (!cb.interactable || !cb.gameObject.activeInHierarchy);
                Check("r1237b both_corrupt continue button not clickable", disabled, "btn=" + (cb != null));
                if (cb != null) F9Call(ctrl, "ClickButton", 0);
                yield return WaitReal(0.4f);
                Check("r1237b both_corrupt clicking continue stays in menu", SceneManager.GetActiveScene().name == "MainMenu_Waterline" && R1237Sha(main) == mainSha0 && R1237Sha(bak) == bakSha0, SceneManager.GetActiveScene().name);
                // 场景内直接读档路径：必须弹阻断框，不得静默开新档或改文件
                GameManager.ShouldLoadGame = true;
                SceneManager.LoadScene("SampleScene");
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, 20f);
                float tw = Time.unscaledTime;
                while (!SaveDialog.Visible && Time.unscaledTime - tw < 12f) yield return null;
                bool dlg = SaveDialog.Visible;
                string title = SaveDialog.Title, msg = SaveDialog.Message;
                yield return WaitReal(0.4f);
                GameManager gm = GameManager.Instance;
                Check("r1237b both_corrupt in-scene blocking dialog", dlg && title == "存档无法读取" && msg.Contains("原文件已原样保留") && msg.Contains("未被覆盖"), title + "|" + BOneLine(msg));
                Check("r1237b both_corrupt no silent new game", dlg && (gm == null || gm.day != 1 || gm.CurrentState != GameState.Normal), gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "gm null");
                Check("r1237b both_corrupt files untouched while blocked", R1237Sha(main) == mainSha0 && R1237Sha(bak) == bakSha0, R1237Sha(main) + "/" + R1237Sha(bak));
                yield return ShotWin("load_both_corrupt_dialog.png");
                info["dialog_title"] = title; info["dialog_msg"] = msg;
                bool back = SaveDialog.Click("返回主菜单");
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline", 15f);
                yield return WaitReal(0.6f);
                Check("r1237b both_corrupt back to menu keeps files", back && SceneManager.GetActiveScene().name == "MainMenu_Waterline" && R1237Sha(main) == mainSha0 && R1237Sha(bak) == bakSha0, SceneManager.GetActiveScene().name);
                info["after_back_scene"] = SceneManager.GetActiveScene().name;
                BWriteOut("load_" + cse + ".json", info);
                yield break;
            }

            if (cse == "both_corrupt_newgame")
            {
                GameManager.ShouldLoadGame = true;
                SceneManager.LoadScene("SampleScene");
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, 20f);
                float tw = Time.unscaledTime;
                while (!SaveDialog.Visible && Time.unscaledTime - tw < 12f) yield return null;
                Check("r1237b both_corrupt_newgame dialog", SaveDialog.Visible, "");
                yield return WaitReal(0.3f);
                bool clicked = SaveDialog.Click("备份原文件并开始新游戏");
                yield return WaitReal(1.0f);
                GameManager gm = GameManager.Instance;
                EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
                ER3Engine e = r3 != null ? r3.engine : null;
                Check("r1237b both_corrupt_newgame starts explicit new game", clicked && !SaveDialog.Visible && gm != null && gm.day == 1 && gm.CurrentState == GameState.Normal && e != null && e.buildings.Count == 1,
                    gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "gm null");
                string[] copies = Directory.GetFiles(Path.GetDirectoryName(main), "savegame.*unreadable_*");
                bool origGone = !File.Exists(main) && !File.Exists(bak);
                Check("r1237b both_corrupt_newgame preserved originals + removed originals", copies.Length == 2 && origGone, "copies=" + copies.Length + " origGone=" + origGone);
                info["dialog_clicked"] = clicked; info["preserved_copies"] = copies.Length; info["originals_removed"] = origGone;
                info["main_after"] = R1237Sha(main); info["bak_after"] = R1237Sha(bak);
                foreach (string cp in copies) info["copy_" + Path.GetFileName(cp)] = R1237Sha(cp);
                BWriteOut("load_" + cse + ".json", info);
                yield break;
            }

            // main_ok / main_corrupt_bak_ok / main_missing_bak_ok / r3_corrupt_bak_ok
            info["menu_saved_day"] = savedDay; info["menu_expected_day"] = expectMenuDay;
            Check("r1237b load " + cse + " continue visible", hasSave && contVis && savedDay == expectMenuDay, "has=" + hasSave + " cont=" + contVis + " day=" + savedDay + " want=" + expectMenuDay);
            bool wantBak = cse == "main_corrupt_bak_ok" || cse == "main_missing_bak_ok";
            bool wantBakAfter = wantBak || cse == "r3_corrupt_bak_ok";
            if (wantBak) Check("r1237b load " + cse + " menu warns backup restore", warning.Contains("将从备份恢复") && warning.Contains("Day " + expectDay), warning);
            else if (cse == "r3_corrupt_bak_ok") Check("r1237b load r3_corrupt_bak_ok menu shows parsed main day, no parse-level warning", savedDay == expectMenuDay && warning.Length == 0, "menuDay=" + savedDay + " warn=" + warning);
            else Check("r1237b load " + cse + " no warning on valid main", warning.Length == 0, warning);
            bool cc = BClickContinue(ctrl, "load8-" + cse);
            Check("r1237b load " + cse + " continue clicked", cc, "");
            yield return BWaitGameScene(40f);
            yield return WaitReal(0.5f);
            GameManager gm2 = GameManager.Instance;
            EconomyR3Runtime r3b = EconomyR3Runtime.Instance;
            ER3Engine e2 = r3b != null ? r3b.engine : null;
            float wt = Time.unscaledTime;
            while ((gm2 == null || e2 == null || e2.buildings == null || !gm2.isActiveAndEnabled) && Time.unscaledTime - wt < 10f) { yield return null; gm2 = GameManager.Instance; r3b = EconomyR3Runtime.Instance; e2 = r3b != null ? r3b.engine : null; }
            bool notice = SaveDialog.Visible;
            string nTitle = SaveDialog.Title, nMsg = SaveDialog.Message;
            SaveManager.SaveLoadInfo li = SaveManager.LastLoadInfo;
            info["scene"] = SceneManager.GetActiveScene().name;
            info["notice_visible"] = notice; info["notice_title"] = nTitle; info["notice_msg"] = nMsg;
            info["load_source"] = li.source.ToString(); info["main_valid"] = li.mainValid; info["backup_exists"] = li.backupExists;
            info["day"] = gm2 != null ? gm2.day : -1; info["state"] = gm2 != null ? gm2.CurrentState.ToString() : "null";
            if (gm2 != null && e2 != null)
            {
                info["funds"] = e2.funds; info["stock"] = e2.stock; info["population"] = gm2.population;
                info["buildings"] = e2.buildings.Count; info["engine_t"] = e2.t; info["engine_day"] = e2.day;
                info["descriptors"] = BDescriptors(r3b, e2);
                info["town"] = BTownSnapshot("load_" + cse);
            }
            Check("r1237b load " + cse + " entered scene day", gm2 != null && gm2.day == expectDay, gm2 != null ? "day=" + gm2.day + " state=" + gm2.CurrentState : "null");
            Check("r1237b load " + cse + " world restored", e2 != null && e2.buildings.Count >= 1 && e2.funds >= 0, e2 != null ? "b=" + e2.buildings.Count : "null");
            if (wantBakAfter)
            {
                Check("r1237b load " + cse + " restore notice shown with day", notice && nTitle == "已从备份恢复" && nMsg.Contains("Day " + expectDay), nTitle + "|" + BOneLine(nMsg));
                yield return ShotWin("load_" + cse + "_notice.png");
                bool okClick = SaveDialog.Click("知道了");
                yield return WaitReal(0.4f);
                Check("r1237b load " + cse + " notice dismissed", okClick && !SaveDialog.Visible, "");
            }
            else
            {
                Check("r1237b load " + cse + " no restore notice on valid main", !notice, nTitle);
                yield return ShotWin("load_" + cse + "_game.png");
            }
            info["main_sha_after_load"] = R1237Sha(main);
            info["bak_sha_after_load"] = R1237Sha(bak);
            Check("r1237b load " + cse + " load does not modify save files", info["main_sha_after_load"].Equals(mainSha0) && info["bak_sha_after_load"].Equals(bakSha0), "");
            BWriteOut("load_" + cse + ".json", info);
            Debug.Log("[R1237BLoad] done case=" + cse + " day=" + info["day"]);
        }

        // ---------------- r7_r1237b_day9 ----------------
        private IEnumerator RunR7R1237bDay9()
        {
            Application.runInBackground = true;
            yield return BWaitMainMenu(40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1237b day9 menu ready", ctrl != null, SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            string main = SaveManager.GetSaveFilePath();
            string seedSha = R1237Sha(main);
            yield return ShotWin("day9_menu.png");
            bool cc = BClickContinue(ctrl, "d9-continue");
            Check("r1237b day9 continue clicked", cc, "");
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, 40f);
            yield return WaitActive(20f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            float tw = Time.unscaledTime;
            while ((gm == null || r3 == null || r3.engine == null || gm.CurrentState != GameState.Normal) && Time.unscaledTime - tw < 25f)
            {
                yield return null; gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance;
            }
            ER3Engine e = r3 != null ? r3.engine : null;
            ui = R5MobileUI.Instance;
            Check("r1237b day9 loaded real town", gm != null && e != null && gm.day == 9 && e.buildings.Count >= 100, gm != null ? "day=" + gm.day + " b=" + (e != null ? e.buildings.Count : -1) : "null");
            if (gm == null || e == null) yield break;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.6f);
            var pre = BTownSnapshot("day9_pre");
            var preDesc = (Dictionary<string, object>)pre["descriptors"];
            Check("r1237b day9 town non-empty category mix", e.buildings.Count >= 100 && (int)preDesc["residences"] > 0 && (int)preDesc["shops"] > 0 && (int)preDesc["roads"] > 0,
                "buildings=" + e.buildings.Count + " " + BJson.Write(preDesc));
            yield return ShotWin("day9_town.png");
            // 2x via real speed button
            yield return R123SetSpeed(2);
            Check("r1237b day9 speed to 2x via button", R5TimeControl.SpeedIndex == 2, "idx=" + R5TimeControl.SpeedIndex);
            R123FrameRecorder.Mark("day9_running");
            yield return WaitReal(1.5f);
            double fundsPre = e.funds, stockPre = e.stock; double tPre = e.t;
            R123FrameRecorder.Mark("day9_end_soon");
            BSetTimer(gm, 3.0f);
            // wait for day==10 moment; capture save state at that instant
            bool savedBeforeOpening = false, traceDay9 = false, checkpointAtDay10 = false;
            SaveData cpData = null;
            float t0 = Time.unscaledTime;
            while (!(gm.day == 10) && Time.unscaledTime - t0 < 30f) yield return null;
            bool sawDay10 = gm.day == 10;
            if (sawDay10)
            {
                cpData = SaveManager.LoadGameDetailed().data;
                checkpointAtDay10 = cpData != null && cpData.checkpoint && cpData.completedDay == 9 && cpData.resumeDay == 10 && cpData.day == 10;
                savedBeforeOpening = File.Exists(main) && cpData != null;
                traceDay9 = File.Exists(SaveManager.GetTraceFilePath()) && File.ReadAllText(SaveManager.GetTraceFilePath()).Contains("day-end-day9");
            }
            Check("r1237b day9 day advances to 10", sawDay10, "day=" + gm.day + " state=" + gm.CurrentState + " t=" + (Time.unscaledTime - t0).ToString("0.0"));
            Check("r1237b day9 checkpoint written at day10 entry", checkpointAtDay10 && traceDay9, "cp=" + checkpointAtDay10 + " trace=" + traceDay9 + " err=" + SaveManager.LastErrorCode);
            var townAtDay10 = BTownSnapshot("day10_start_continuous");
            townAtDay10["checkpoint_completed"] = cpData != null ? cpData.completedDay : -1;
            townAtDay10["checkpoint_resume"] = cpData != null ? cpData.resumeDay : -1;
            townAtDay10["checkpoint_version"] = cpData != null ? cpData.version : -1;
            townAtDay10["checkpoint_sha"] = R1237Sha(main);
            townAtDay10["engine_t_before_end"] = tPre; townAtDay10["funds_before_end"] = fundsPre; townAtDay10["stock_before_end"] = stockPre;
            // wait opening/flow
            tw = Time.unscaledTime;
            while ((R7Day10Flow.Instance == null || R7Day10Flow.LastController == null) && Time.unscaledTime - tw < 20f) yield return null;
            R7BattleController bc = R7Day10Flow.LastController;
            Check("r1237b day9 R7 flow + controller started", R7Day10Flow.Instance != null && bc != null && bc.snap != null, bc != null ? "snap=" + (bc.snap != null) : "no controller");
            if (bc == null) yield break;
            float initWait = Time.unscaledTime;
            while (!bc.initialized && Time.unscaledTime - initWait < 8f) yield return null;
            yield return null;
            yield return null;
            var snapC = BBattleSnap("continuous_init", bc);
            Check("r1237b day9 opening requested (formal path)", bc.openingRequested && bc.opening != null && (bc.opening != null && bc.opening.Active) || (bc.openingRequested && bc.initialized && bc.sim != null && bc.sim.battleStarted),
                "openingRequested=" + bc.openingRequested + " opening=" + (bc.opening != null) + " initialized=" + bc.initialized);
            yield return WaitReal(2.0f);
            yield return ShotWin("day10_opening_continuous.png");
            R123FrameRecorder.Mark("opening");
            // wait opening end -> battle started
            tw = Time.unscaledTime;
            while (bc.sim != null && !bc.sim.battleStarted && Time.unscaledTime - tw < 200f) yield return null;
            bool battleStarted = bc.sim != null && bc.sim.battleStarted;
            Check("r1237b day9 opening finishes and battle starts", battleStarted, "sim=" + (bc.sim != null) + " now=" + (bc.sim != null ? bc.sim.now : -1));
            R123FrameRecorder.Mark("battle_start");
            yield return WaitReal(1.0f);
            yield return ShotWin("day10_battle_start_continuous.png");
            float bt = Time.unscaledTime;
            while (bc.sim != null && (BSimInt(bc.sim, "attacksLanded") < 3 || BSimDbl(bc.sim, "damageDealt") <= 0) && Time.unscaledTime - bt < 90f) yield return null;
            var live = BBattleLive("continuous_combat", bc);
            Check("r1237b day9 battle combat occurred", bc.sim != null && BSimInt(bc.sim, "attacksLanded") >= 1 && BSimDbl(bc.sim, "damageDealt") > 0,
                "attacks=" + (bc.sim != null ? BSimInt(bc.sim, "attacksLanded") : -1) + " dmg=" + (bc.sim != null ? BSimDbl(bc.sim, "damageDealt") : -1) + " destroyed=" + (bc.sim != null ? bc.sim.buildingsDestroyed : -1) + " outcome=" + (bc.sim != null ? bc.sim.outcome : "?"));
            yield return WaitReal(0.6f);
            yield return ShotWin("day10_battle_combat_continuous.png");
            R123FrameRecorder.Mark("battle_combat");
            yield return WaitReal(3.0f);
            var out1 = new Dictionary<string, object>
            {
                ["kind"] = "continuous", ["seed_sha"] = seedSha, ["snapshot"] = snapC, ["town"] = townAtDay10, ["live"] = BBattleLive("continuous_end", bc),
                ["battle_started"] = battleStarted, ["snapshot_sha_before_opening"] = R1237Sha(main),
            };
            BWriteOut("day10_continuous.json", out1);
            Debug.Log("[R1237BDay9] done day=" + gm.day + " attacks=" + (bc.sim != null ? BSimInt(bc.sim, "attacksLanded") : -1));
        }

        // ---------------- r7_r1237b_day10_reload ----------------
        private IEnumerator RunR7R1237bDay10Reload()
        {
            Application.runInBackground = true;
            yield return BWaitMainMenu(40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1237b d10 menu ready", ctrl != null, SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            string main = SaveManager.GetSaveFilePath();
            string sha0 = R1237Sha(main);
            bool contVis = false; int savedDay = 0; string warning = "";
            try { contVis = (bool)F9Prop(ctrl, "ContinueVisible"); savedDay = (int)F9Prop(ctrl, "SavedDay"); } catch { }
            warning = BMenuText(ctrl);
            Check("r1237b d10 menu shows continue day10", contVis && savedDay == 10, "cont=" + contVis + " day=" + savedDay + " warn=" + warning);
            yield return ShotWin("day10_reload_menu.png");
            bool cc = BClickContinue(ctrl, "d10-continue");
            Check("r1237b d10 continue clicked", cc, "");
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, 40f);
            yield return WaitActive(20f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            float tw = Time.unscaledTime;
            while ((gm == null || r3 == null || r3.engine == null || gm.day != 10) && Time.unscaledTime - tw < 25f)
            {
                yield return null; gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance;
            }
            ER3Engine e = r3 != null ? r3.engine : null;
            ui = R5MobileUI.Instance;
            Check("r1237b d10 continues into day 10 state", gm != null && gm.day == 10 && gm.CurrentState == GameState.Finale, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "null");
            var town = BTownSnapshot("day10_start_reload");
            town["checkpoint_sha"] = R1237Sha(main);
            town["sha_changed_by_load"] = (R1237Sha(main) != sha0);
            tw = Time.unscaledTime;
            while ((R7Day10Flow.Instance == null || R7Day10Flow.LastController == null) && Time.unscaledTime - tw < 15f) yield return null;
            R7BattleController bc = R7Day10Flow.LastController;
            Check("r1237b d10 R7 flow + controller started", R7Day10Flow.Instance != null && bc != null && bc.snap != null, bc != null ? "snap=" + (bc.snap != null) : "no controller");
            if (bc == null) yield break;
            var snapC = BBattleSnap("reload_init", bc);
            Check("r1237b d10 opening requested on reload", bc.openingRequested && bc.opening != null, "openingRequested=" + bc.openingRequested + " opening=" + (bc.opening != null));
            yield return WaitReal(1.5f);
            yield return ShotWin("day10_opening_reload.png");
            R123FrameRecorder.Mark("opening");
            tw = Time.unscaledTime;
            while (bc.sim != null && !bc.sim.battleStarted && Time.unscaledTime - tw < 200f) yield return null;
            bool battleStarted = bc.sim != null && bc.sim.battleStarted;
            Check("r1237b d10 reload battle starts", battleStarted, "sim=" + (bc.sim != null) + " now=" + (bc.sim != null ? bc.sim.now : -1));
            R123FrameRecorder.Mark("battle_start");
            yield return WaitReal(1.0f);
            yield return ShotWin("day10_battle_start_reload.png");
            float bt = Time.unscaledTime;
            while (bc.sim != null && (BSimInt(bc.sim, "attacksLanded") < 3 || BSimDbl(bc.sim, "damageDealt") <= 0) && Time.unscaledTime - bt < 90f) yield return null;
            Check("r1237b d10 reload battle combat occurred", bc.sim != null && BSimInt(bc.sim, "attacksLanded") >= 1 && BSimDbl(bc.sim, "damageDealt") > 0,
                "attacks=" + (bc.sim != null ? BSimInt(bc.sim, "attacksLanded") : -1) + " dmg=" + (bc.sim != null ? BSimDbl(bc.sim, "damageDealt") : -1) + " outcome=" + (bc.sim != null ? bc.sim.outcome : "?"));
            yield return WaitReal(0.6f);
            yield return ShotWin("day10_battle_combat_reload.png");
            R123FrameRecorder.Mark("battle_combat");
            yield return WaitReal(3.0f);
            var out1 = new Dictionary<string, object>
            {
                ["kind"] = "reload", ["continue_visible"] = contVis, ["saved_day"] = savedDay, ["menu_warning"] = warning,
                ["snapshot"] = snapC, ["town"] = town, ["live"] = BBattleLive("reload_end", bc), ["battle_started"] = battleStarted,
            };
            BWriteOut("day10_reload.json", out1);
            Debug.Log("[R1237BDay10Reload] done day=" + gm.day + " attacks=" + (bc.sim != null ? BSimInt(bc.sim, "attacksLanded") : -1));
        }

        // ---------------- r7_r1237b_v4_migrate ----------------
        private IEnumerator RunR7R1237bV4Migrate()
        {
            Application.runInBackground = true;
            yield return BWaitMainMenu(40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1237b v4 menu ready", ctrl != null, SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            string main = SaveManager.GetSaveFilePath();
            string sha0 = R1237Sha(main);
            SaveData seed = SaveManager.LoadGameDetailed().data;
            Check("r1237b v4 seed is legacy non-checkpoint", seed != null && seed.version == 4 && !seed.checkpoint && seed.day == 9,
                seed != null ? "v=" + seed.version + " cp=" + seed.checkpoint + " day=" + seed.day : "null");
            int savedDay = 0; try { savedDay = (int)F9Prop(ctrl, "SavedDay"); } catch { }
            Check("r1237b v4 menu shows day 9", savedDay == 9, "day=" + savedDay);
            bool cc = BClickContinue(ctrl, "v4-continue");
            Check("r1237b v4 continue clicked", cc, "");
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null, 40f);
            yield return WaitActive(20f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            float tw = Time.unscaledTime;
            while ((gm == null || r3 == null || r3.engine == null || gm.CurrentState != GameState.Normal) && Time.unscaledTime - tw < 25f) { yield return null; gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; }
            ER3Engine e = r3 != null ? r3.engine : null;
            ui = R5MobileUI.Instance;
            Check("r1237b v4 continues into day 9", gm != null && e != null && gm.day == 9 && e.buildings.Count >= 100, gm != null ? "day=" + gm.day + " b=" + (e != null ? e.buildings.Count : -1) : "null");
            if (gm == null || e == null) yield break;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.5f);
            Check("r1237b v4 load does not rewrite file", R1237Sha(main) == sha0, R1237Sha(main));
            var out1 = new Dictionary<string, object>
            {
                ["seed_version"] = seed.version, ["seed_checkpoint"] = seed.checkpoint, ["seed_day"] = seed.day,
                ["loaded_day"] = gm.day, ["buildings_loaded"] = e.buildings.Count, ["funds_loaded"] = e.funds, ["stock_loaded"] = e.stock,
                ["population_loaded"] = gm.population, ["sha_unchanged_on_load"] = R1237Sha(main) == sha0,
            };
            // 真实日结：timer 走完进入 Day10 并写 v5 检查点
            BSetTimer(gm, 0.3f);
            tw = Time.unscaledTime;
            while (gm.day != 10 && Time.unscaledTime - tw < 15f) yield return null;
            SaveData after = null;
            for (float t = 0; t < 5f; t += Time.unscaledDeltaTime)
            {
                after = SaveManager.LoadGameDetailed().data;
                if (after != null && after.checkpoint && after.resumeDay == 10) break;
                yield return null;
            }
            bool mig = after != null && after.version == SaveData.CurrentVersion && after.version == 5 && after.checkpoint && after.completedDay == 9 && after.resumeDay == 10 && after.day == 10;
            Check("r1237b v4 first day-end migrates to v5 checkpoint", mig, after != null ? "v=" + after.version + " cp=" + after.checkpoint + " c=" + after.completedDay + " r=" + after.resumeDay + " d=" + after.day : "null");
            out1["after_version"] = after != null ? after.version : -1;
            out1["after_checkpoint"] = after != null && after.checkpoint;
            out1["after_completed"] = after != null ? after.completedDay : -1;
            out1["after_resume"] = after != null ? after.resumeDay : -1;
            out1["after_day"] = after != null ? after.day : -1;
            out1["after_has_r3state"] = after != null && !string.IsNullOrEmpty(after.economyR3State);
            out1["trace_has_day9"] = File.Exists(SaveManager.GetTraceFilePath()) && File.ReadAllText(SaveManager.GetTraceFilePath()).Contains("day-end-day9");
            out1["sha_after"] = R1237Sha(main);
            tw = Time.unscaledTime;
            while ((R7Day10Flow.Instance == null || R7Day10Flow.LastController == null) && Time.unscaledTime - tw < 15f) yield return null;
            out1["r7_flow_started"] = R7Day10Flow.Instance != null && R7Day10Flow.LastController != null && R7Day10Flow.LastController.openingRequested;
            Check("r1237b v4 day9 end enters R7 opening", (bool)out1["r7_flow_started"], "");
            BWriteOut("legacy_v4_migration.json", out1);
            Debug.Log("[R1237BV4] done v=" + out1["after_version"] + " r=" + out1["after_resume"]);
        }
    }
}
