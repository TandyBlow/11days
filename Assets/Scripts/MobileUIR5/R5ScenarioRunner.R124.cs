using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.4 progression acceptance: drop clicks, day-9 gate, layout/occlusion, media capture, save cases.
    public partial class R5ScenarioRunner
    {
        private bool r124LastClaimOk;
        private int r124Claims;
        private string r124ClaimNote = "";
        private double r124Orig;

        private double R124EventReal(Dictionary<string, object> ev)
        {
            double r = J.Num(ev, "real");
            if (r > 0 && r124Orig > 0) return Math.Round(r - r124Orig, 2);
            return Math.Round(R124RealAt(J.Num(ev, "t")), 2);
        }

        private IEnumerator R124ClaimAllDrops(float maxSeconds)
        {
            R5MobileUI u = R5MobileUI.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            r124LastClaimOk = false; r124ClaimNote = "";
            if (u == null || u.dropLayer == null || e == null) { r124ClaimNote = "no ui/engine"; yield break; }
            float t0 = Time.unscaledTime;
            int guard = 0;
            while (e.HasPendingDrops && Time.unscaledTime - t0 < maxSeconds && guard++ < 64)
            {
                if (u.dropLayer.FlightActive) { yield return null; continue; }
                int c0 = u.dropLayer.ClaimedCount;
                bool clicked = false;
                if (u.dropLayer.VisibleDropCount > 0)
                {
                    RectTransform vr = u.dropLayer.VisRoot(0);
                    Vector2 vc;
                    if (vr != null && u.RectCenterSafe(vr, out vc)) clicked = ClickSafe("r124-drop", vc);
                }
                else if (u.dropLayer.ChipVisible)
                {
                    Vector2 chipC;
                    if (u.RectCenterSafe(u.dropLayer.ChipRoot, out chipC)) { ClickSafe("r124-drop-chip", chipC); yield return WaitReal(0.45f); }
                    continue;
                }
                if (!clicked) { r124ClaimNote = "no clickable drop pending=" + e.PendingDropCount + " vis=" + u.dropLayer.VisibleDropCount; yield return null; continue; }
                float fw = Time.unscaledTime;
                while (u.dropLayer.FlightActive && Time.unscaledTime - fw < 2f) yield return null;
                if (u.dropLayer.ClaimedCount > c0) { r124Claims++; r124LastClaimOk = true; }
                yield return WaitReal(0.05f);
            }
            if (e.HasPendingDrops) { r124LastClaimOk = false; r124ClaimNote = "left pending=" + e.PendingDropCount + " " + r124ClaimNote; }
        }

        private IEnumerator R124ShotPng(string file, int w = 1280, int h = 720)
        {
            yield return BeginRt(w, h);
            yield return WaitFrames(3);
            yield return Grab(file);
            yield return EndRt();
            yield return WaitReal(0.2f);
        }

        // ---------------- r124_gate: day-9 pending drop gate with real buttons
        private IEnumerator RunR124Gate()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            f9Report.Clear(); f9Shots.Clear();
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui = R5MobileUI.Instance;
            ui.touch.InjectMode = true;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r124 gate ready", gm != null && e != null && ui != null && !PrologueBridge.TutorialActive, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "null");
            if (gm == null || e == null) yield break;
            ER3Building house = null;
            foreach (ER3Building b in e.buildings) if (b.bid == "harbor_hut" && b.state == 1) { house = b; break; }
            Check("r124 gate house", house != null, house != null ? "uid=" + house.uid : "none");
            if (house == null) yield break;
            yield return R123SetSpeed(2);
            float tw = Time.unscaledTime;
            while (!house.income_ready && Time.unscaledTime - tw < 25f) yield return null;
            Check("r124 gate income ready", house.income_ready, "ready=" + house.income_ready + " wait=" + (Time.unscaledTime - tw).ToString("0.0"));
            yield return R123TapBody(house.uid, 6f);
            yield return WaitReal(0.3f);
            Check("r124 gate pending drop created by collect", e.HasPendingDrops && e.PendingAmount("funds") > 0.01,
                "pending=" + e.PendingDropCount + " funds=" + e.PendingAmount("funds").ToString("0.###"));
            yield return PrepareDay(9);
            yield return WaitReal(0.4f);
            yield return R1237SkipIntro(ui);
            e = r3.engine; gm = GameManager.Instance; ui = R5MobileUI.Instance; ui.touch.InjectMode = true;
            Check("r124 gate day9 keeps pending", gm.day == 9 && e.HasPendingDrops, "day=" + gm.day + " pending=" + e.PendingDropCount + " funds=" + e.PendingAmount("funds").ToString("0.###"));
            yield return R123SetSpeed(2);
            BSetTimer(gm, 0.3f);
            tw = Time.unscaledTime;
            while (!R5TimeControl.DayEndHold && Time.unscaledTime - tw < 6f) yield return null;
            yield return WaitReal(0.4f);
            bool gateVis = ui.dropLayer.GateVisible && R5TimeControl.DayEndHold && gm.day == 9;
            Check("r124 gate holds day9 before settlement", gateVis, "gate=" + ui.dropLayer.GateVisible + " hold=" + R5TimeControl.DayEndHold + " day=" + gm.day);
            yield return R124ShotPng("r124_day9_gate.png");
            Button locBtn = null, clmBtn = null;
            if (ui.dropLayer.GatePanel != null)
            {
                foreach (Button b in ui.dropLayer.GatePanel.GetComponentsInChildren<Button>(true))
                {
                    TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
                    if (t == null || !b.gameObject.activeInHierarchy) continue;
                    if (t.text == "定位" && locBtn == null) locBtn = b;
                    if (t.text == "领取" && clmBtn == null) clmBtn = b;
                }
            }
            Check("r124 gate buttons visible", locBtn != null && clmBtn != null, "loc=" + (locBtn != null) + " claim=" + (clmBtn != null));
            if (locBtn != null)
            {
                Vector2 cam0 = ui.CameraCtrl.ExternalPosition;
                F9ClickButton(locBtn, "r124-gate-locate");
                yield return WaitReal(0.6f);
                Check("r124 gate locate moves camera", Vector2.Distance(ui.CameraCtrl.ExternalPosition, cam0) > 0.005f, "d=" + Vector2.Distance(ui.CameraCtrl.ExternalPosition, cam0).ToString("0.000"));
            }
            double funds0 = e.funds;
            if (clmBtn != null)
            {
                F9ClickButton(clmBtn, "r124-gate-claim");
                float fw = Time.unscaledTime;
                while (ui.dropLayer.FlightActive && Time.unscaledTime - fw < 2f) yield return null;
                yield return WaitReal(0.35f);
                Check("r124 gate claim credits funds", e.funds > funds0 + 0.01, "fundsΔ=" + (e.funds - funds0).ToString("0.###") + " pending=" + e.PendingDropCount);
            }
            tw = Time.unscaledTime;
            while (gm.day == 9 && Time.unscaledTime - tw < 20f) yield return null;
            Check("r124 gate closes and advances to day10", gm.day == 10 && !ui.dropLayer.GateVisible, "day=" + gm.day + " gate=" + ui.dropLayer.GateVisible + " state=" + gm.CurrentState);
            Check("r124 gate no drops enter battle", !e.HasPendingDrops && e.PendingDropCount == 0, "pending=" + e.PendingDropCount);
            Debug.Log("[R124Gate] done day=" + gm.day + " state=" + gm.CurrentState);
        }

        // ---------------- r124_save: v6 checkpoint, old v5 migration, pending drops restore, corrupt block
        private IEnumerator RunR124Save()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r124 save ready", gm != null && r3 != null && e != null && gm.day == 1 && gm.CurrentState == GameState.Normal, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "null");
            if (gm == null || e == null) yield break;
            string savePath = SaveManager.GetSaveFilePath();
            var rows = new List<Dictionary<string, object>>();
            Action<string, bool, string, string> addRow = (cse, ok, detail, note) =>
            {
                rows.Add(new Dictionary<string, object>
                {
                    ["case"] = cse, ["ok"] = ok, ["detail"] = detail, ["note"] = note,
                    ["version_expected"] = SaveData.CurrentVersion,
                    ["day"] = GameManager.Instance != null ? GameManager.Instance.day : -1,
                });
            };
            BuildingData hut = R5Data.DataFor("harbor_hut", false);
            int hx = -1, hy = -1;
            bool found = hut != null && R123FindCell(hut, 0, false, out hx, out hy);
            int uid = found ? TrySpawn("harbor_hut", hx, hy) : -1;
            yield return null;
            BSetTimer(gm, 0.25f);
            float tw = Time.unscaledTime;
            while (!(gm.day == 2 && File.Exists(savePath)) && Time.unscaledTime - tw < 20f) yield return null;
            SaveData sd = SaveManager.LoadGame();
            bool v6 = sd != null && sd.version == SaveData.CurrentVersion && sd.checkpoint && sd.completedDay == 1 && sd.resumeDay == 2 && sd.day == 2;
            bool hasProg = sd != null && sd.economyR3State != null && sd.economyR3State.Contains("\"progression\"") && sd.economyR3State.Contains("\"drops\"");
            addRow("new_v6_day1_to_day2_checkpoint", v6 && hasProg, "v=" + (sd != null ? sd.version : -1) + " cp=" + (sd != null && sd.checkpoint) + " progInState=" + hasProg, "uid=" + uid + " path=" + savePath);
            Check("r124 save v6 checkpoint written with progression", v6 && hasProg, "v=" + (sd != null ? sd.version : -1) + " prog=" + hasProg);
            double savedFunds = e.funds; int savedBuildings = e.buildings.Count;
            gm.LoadGameState();
            yield return WaitReal(0.6f);
            yield return R1237SkipIntro(ui);
            r3 = EconomyR3Runtime.Instance; gm = GameManager.Instance; ER3Engine e2 = r3 != null ? r3.engine : null;
            bool reloadOk = e2 != null && gm != null && gm.day == 2 && Mathf.Abs((float)(e2.funds - savedFunds)) < 0.01f && e2.buildings.Count == savedBuildings;
            addRow("reload_v6_checkpoint", reloadOk, "day=" + (gm != null ? gm.day : -1) + " funds=" + (e2 != null ? e2.funds : -1) + " b=" + (e2 != null ? e2.buildings.Count : -1), "savedFunds=" + savedFunds + " savedBuildings=" + savedBuildings);
            Check("r124 save v6 reload retains day/funds/buildings", reloadOk, "day=" + (gm != null ? gm.day : -1) + " e2=" + (e2 != null));

            // old v5-style checkpoint without progression/drops fields
            if (e2 != null && sd != null)
            {
                SaveData old = SaveManager.LoadGame();
                var root = J.Obj(ER3Json.Parse(old.economyR3State));
                var engState = root != null ? J.Obj(root, "engine") : null;
                if (engState != null)
                {
                    engState.Remove("progression");
                    engState.Remove("drops");
                    engState.Remove("next_drop_id");
                }
                root["engine"] = engState;
                old.economyR3State = ER3Json.Write(root, false);
                old.version = 5;
                old.checkpoint = true;
                old.completedDay = 1;
                old.resumeDay = 2;
                old.day = 2;
                SaveManager.SaveGame(old);
                gm.LoadGameState();
                yield return WaitReal(0.6f);
                yield return R1237SkipIntro(ui);
                r3 = EconomyR3Runtime.Instance; ER3Engine e3 = r3 != null ? r3.engine : null;
                bool legacyOk = e3 != null && e3.progression_legacy_migrated && e3.Unlocked("harbor_hut") && e3.legacy_unlocked.Count > 0;
                addRow("old_v5_no_progression_migrates", legacyOk,
                    "engine=" + (e3 != null) + " migrated=" + (e3 != null && e3.progression_legacy_migrated) + " legacyUnlocked=" + (e3 != null ? e3.legacy_unlocked.Count : -1) + " harborUnlocked=" + (e3 != null && e3.Unlocked("harbor_hut")),
                    "xp=" + (e3 != null ? e3.xp : -1) + " level=" + (e3 != null ? e3.Level : -1));
                Check("r124 save old v5 saves migrate with legacy unlock grant", legacyOk,
                    "migrated=" + (e3 != null && e3.progression_legacy_migrated) + " legacy=" + (e3 != null ? e3.legacy_unlocked.Count : -1));

                // pending drops survive checkpoint and can be claimed after reload
                if (e3 != null)
                {
                    int anchorUid = e3.fountain != null ? e3.fountain.uid : 0;
                    var dd = e3.CreateDrop("funds", 12.34, anchorUid, "fountain", "residence", "neighbors", e3.fountain != null ? e3.fountain.x : 0, e3.fountain != null ? e3.fountain.y : 0);
                    SaveData cur = SaveManager.LoadGame();
                    r3.FillSaveData(cur);
                    SaveManager.SaveGame(cur);
                    gm.LoadGameState();
                    yield return WaitReal(0.8f);
                    r3 = EconomyR3Runtime.Instance; ui = R5MobileUI.Instance; ER3Engine e4 = r3 != null ? r3.engine : null;
                    yield return R1237SkipIntro(ui);
                    bool pendingRestored = e4 != null && e4.PendingAmount("funds") >= 12.339 && e4.PendingDropCount >= 1;
                    double fBefore = e4 != null ? e4.funds : 0;
                    ui.touch.InjectMode = true;
                    yield return R124ClaimAllDrops(8f);
                    bool claimed = e4 != null && e4.funds >= fBefore + 12.33 && e4.PendingDropCount == 0;
                    addRow("pending_drops_survive_save_and_claim", pendingRestored && claimed,
                        "restored=" + pendingRestored + " pending=" + (e4 != null ? e4.PendingDropCount : -1) + " fundsΔ=" + (e4 != null ? e4.funds - fBefore : -1),
                        "dropId=" + (dd != null ? dd.id : -1) + " note=" + r124ClaimNote);
                    Check("r124 save pending drops persist and credit after reload", pendingRestored && claimed,
                        "restored=" + pendingRestored + " fundsΔ=" + (e4 != null ? e4.funds - fBefore : -1) + " note=" + r124ClaimNote);
                }
            }

            // corrupt r3 payload blocks load without overwriting files
            SaveData bad = new SaveData { version = SaveData.CurrentVersion, checkpoint = true, completedDay = 1, resumeDay = 2, day = 2 };
            bad.economyR3State = "{\"r3_version\":1,\"map_hash\":\"deadbeef0000\",\"engine\":{}}";
            SaveManager.SaveGame(bad);
            try { if (File.Exists(savePath + ".bak")) File.Delete(savePath + ".bak"); } catch { }
            string shaBefore = R1237Sha(savePath);
            gm.LoadGameState();
            yield return WaitReal(0.5f);
            bool dlg = SaveDialog.Visible;
            string title = SaveDialog.Title, msg = SaveDialog.Message;
            string shaAfter = R1237Sha(savePath);
            bool corruptOk = dlg && title == "存档无法读取" && (msg.Contains("损坏") || msg.Contains("不兼容")) && shaBefore == shaAfter;
            addRow("corrupt_r3_blocks_load_files_untouched", corruptOk, "dialog=" + dlg + " title=" + title + " shaSame=" + (shaBefore == shaAfter), msg.Replace("\n", " ").Replace(",", "；"));
            Check("r124 save corrupt r3 blocks load and keeps file", corruptOk, title + " | " + BOneLine(msg));
            r124SaveRows = rows;
            WriteR124Csv("r124_save_cases.csv", new[] { "case", "ok", "detail", "note", "version_expected", "day" }, rows);
            if (dlg) SaveDialog.Click("返回主菜单");
            yield return WaitReal(0.5f);
            Debug.Log("[R124Save] done rows=" + rows.Count);
        }

        private List<Dictionary<string, object>> r124SaveRows;

        private void WriteR124Csv(string file, string[] cols, List<Dictionary<string, object>> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", cols));
            foreach (var r in rows)
            {
                for (int i = 0; i < cols.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    object v = r.ContainsKey(cols[i]) ? r[cols[i]] : "";
                    sb.Append(CsvField(v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture)));
                }
                sb.AppendLine();
            }
            try { File.WriteAllText(Path.Combine(outDir, file), sb.ToString(), new UTF8Encoding(false)); } catch (Exception ex) { Debug.LogWarning("[R124] csv " + file + " " + ex.Message); }
        }

        // ---------------- r124_ui: narrow/wide layouts, quest panel, drop clamp, offscreen chip, zoom
        private IEnumerator RunR124Ui()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear();
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui = R5MobileUI.Instance;
            ui.touch.InjectMode = true;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r124 ui ready", gm != null && e != null && ui != null && !PrologueBridge.TutorialActive, "");
            if (gm == null || e == null) yield break;
            ui.questPanel.SetExpanded(true);
            yield return WaitReal(0.4f);
            int fu = e.fountain != null ? e.fountain.uid : 0;
            e.CreateDrop("funds", 8.8, fu, "fountain", "residence", "neighbors", e.fountain != null ? e.fountain.x : 0, e.fountain != null ? e.fountain.y : 0);
            e.CreateDrop("goods", 5.0, -1, "farm", "harvest", "reclaim", 2, 2);
            yield return WaitReal(0.5f);
            var rows = new List<Dictionary<string, object>>();
            int[][] sizes = { new[] { 720, 1280 }, new[] { 1600, 720 }, new[] { 1280, 720 }, new[] { 2400, 1080 } };
            string[] names = { "narrow", "wide", "std", "ultra" };
            for (int si = 0; si < sizes.Length; si++)
            {
                int w = sizes[si][0], h = sizes[si][1];
                yield return BeginRt(w, h);
                yield return WaitFrames(3);
                yield return WaitReal(0.4f);
                R5Metrics m = ui.Meta;
                List<KeyValuePair<string, Rect>> list = ui.CollectLayoutBounds();
                Rect quest = new Rect(); bool hasQuest = false, questOverlap = false; string overlapKey = "";
                for (int i = 0; i < list.Count; i++)
                {
                    string k = list[i].Key;
                    if (k == "quest.panel") { quest = list[i].Value; hasQuest = true; break; }
                }
                for (int i = 0; i < list.Count; i++)
                {
                    string k = list[i].Key;
                    if (k.StartsWith("quest.") || k.StartsWith("drop.") || k == "toast") continue;
                    if (!hasQuest || list[i].Value.width * list[i].Value.height < 100f) continue;
                    if (list[i].Value.Overlaps(quest)) { questOverlap = true; overlapKey = k; break; }
                }
                bool questIn = hasQuest && quest.xMin >= -1f && quest.yMin >= -1f && quest.xMax <= m.W + 1f && quest.yMax <= m.H + 1f;
                int vis = ui.dropLayer.VisibleDropCount;
                bool dropClampOk = true; string dropNote = "";
                float u = m.u;
                for (int i = 0; i < vis; i++)
                {
                    RectTransform vr = ui.dropLayer.VisRoot(i);
                    if (vr == null) continue;
                    Vector2 p = vr.anchoredPosition;
                    if (p.x < 30f * u || p.y < 30f * u || p.x > m.W - 30f * u || p.y > m.H - 30f * u || (hasQuest && quest.Contains(p)))
                    { dropClampOk = false; dropNote = "p=" + p.ToString("0") + " W=" + m.W.ToString("0") + " H=" + m.H.ToString("0"); break; }
                }
                bool chip = ui.dropLayer.ChipVisible;
                string layoutFile = "r124_layout_" + names[si] + ".png";
                yield return Grab(layoutFile);
                rows.Add(new Dictionary<string, object>
                {
                    ["size"] = names[si] + "_" + w + "x" + h, ["safe_w"] = Math.Round(m.W, 1), ["safe_h"] = Math.Round(m.H, 1), ["u"] = Math.Round(u, 3),
                    ["quest_visible"] = hasQuest, ["quest_rect"] = hasQuest ? (Math.Round(quest.x, 1) + ";" + Math.Round(quest.y, 1) + ";" + Math.Round(quest.width, 1) + ";" + Math.Round(quest.height, 1)) : "",
                    ["quest_in_safe"] = questIn, ["quest_overlap"] = questOverlap, ["overlap_key"] = overlapKey,
                    ["visible_drops"] = vis, ["chip_visible"] = chip, ["drop_clamp_ok"] = dropClampOk, ["drop_note"] = dropNote, ["image"] = layoutFile,
                });
                Check("r124 ui " + names[si] + " " + w + "x" + h + " quest panel clear", hasQuest && questIn && !questOverlap,
                    "rect=" + (hasQuest ? quest.ToString("0") : "none") + " overlap=" + overlapKey + " W=" + m.W.ToString("0") + " H=" + m.H.ToString("0"));
                Check("r124 ui " + names[si] + " drops clamped", dropClampOk && (vis > 0 || chip), "vis=" + vis + " chip=" + chip + " " + dropNote);
                yield return EndRt();
                yield return WaitReal(0.25f);
            }
            // zoom near/mid/far: drops remain reachable or chip locates them
            CameraController cc = ui.CameraCtrl;
            if (cc != null)
            {
                float z0 = cc.MinZoomSize;
                float[] zooms = { z0, Mathf.Min(cc.MaxZoomSize, z0 + 1.6f), cc.MaxZoomSize };
                string[] tags = { "near", "mid", "far" };
                for (int zi = 0; zi < zooms.Length; zi++)
                {
                    cc.ExternalZoom(zooms[zi], null);
                    float zt = Time.unscaledTime;
                    while (Mathf.Abs(cc.ExternalOrthoSize - zooms[zi]) > 0.02f && Time.unscaledTime - zt < 3f) yield return null;
                    yield return WaitReal(0.6f);
                    yield return null; yield return null;
                    int vis = ui.dropLayer.VisibleDropCount;
                    bool chip = ui.dropLayer.ChipVisible;
                    bool ok = (vis > 0 || chip) && e.HasPendingDrops;
                    rows.Add(new Dictionary<string, object>
                    {
                        ["size"] = "zoom_" + tags[zi], ["safe_w"] = Math.Round(ui.Meta.W, 1), ["safe_h"] = Math.Round(ui.Meta.H, 1), ["u"] = Math.Round(ui.Meta.u, 3),
                        ["visible_drops"] = vis, ["chip_visible"] = chip, ["drop_clamp_ok"] = ok, ["drop_note"] = "ortho=" + cc.ExternalOrthoSize.ToString("0.00"),
                    });
                    Check("r124 ui zoom " + tags[zi] + " drop reachable or chip", ok, "ortho=" + cc.ExternalOrthoSize.ToString("0.00") + " vis=" + vis + " chip=" + chip);
                }
            }
            WriteR124Csv("r124_layout.csv", new[] { "size", "safe_w", "safe_h", "u", "quest_visible", "quest_rect", "quest_in_safe", "quest_overlap", "overlap_key", "visible_drops", "chip_visible", "drop_clamp_ok", "drop_note", "image" }, rows);
            Debug.Log("[R124Ui] done rows=" + rows.Count);
        }

        // ---------------- r124_media: real-UI clips for collect / shop and static evidence screenshots
        private IEnumerator RunR124Media()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            f9Report.Clear(); f9Shots.Clear();
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui = R5MobileUI.Instance;
            ui.touch.InjectMode = true;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r124 media ready", gm != null && e != null && ui != null && !PrologueBridge.TutorialActive, "");
            if (gm == null || e == null) yield break;
            yield return R123SetSpeed(1);
            ER3Building house = null, stall = null;
            foreach (ER3Building b in e.buildings)
            {
                if (b.bid == "harbor_hut" && b.state == 1 && house == null) house = b;
                if (b.bid == "stall" && b.state == 1 && stall == null) stall = b;
            }
            Check("r124 media house and stall", house != null && stall != null, "house=" + (house != null ? house.uid : -1) + " stall=" + (stall != null ? stall.uid : -1));
            if (house == null || stall == null) yield break;

            // clip 1: residence collect -> drop -> click -> flight -> funds
            yield return R123PanToCell(house.x, house.y, house.w, house.h, null, 3f);
            float tw = Time.unscaledTime;
            while (!house.income_ready && Time.unscaledTime - tw < 25f) yield return null;
            Check("r124 media house income ready", house.income_ready, "wait=" + (Time.unscaledTime - tw).ToString("0.0"));
            string clip1 = Path.Combine(outDir, "frames_collect");
            R123FrameRecorder.Begin(clip1, 30, 86, 30f);
            yield return WaitReal(1.2f);
            R123FrameRecorder.Mark("ready");
            double f0 = e.funds;
            yield return R123TapBody(house.uid, 6f);
            yield return WaitReal(1.2f);
            R123FrameRecorder.Mark("drop_visible");
            yield return ShotWin("r124_collect_drop.png");
            yield return R124ClaimAllDrops(6f);
            yield return WaitReal(1.0f);
            R123FrameRecorder.Mark("credited");
            bool c1 = r124LastClaimOk && e.funds > f0 + 0.01;
            Check("r124 media collect clip credited", c1, "fundsΔ=" + (e.funds - f0).ToString("0.###") + " note=" + r124ClaimNote);
            // second cycle shows live island clock and another drop
            tw = Time.unscaledTime;
            while (!house.income_ready && Time.unscaledTime - tw < 18f) yield return null;
            yield return R123TapBody(house.uid, 6f);
            yield return WaitReal(1.2f);
            R123FrameRecorder.Mark("drop_visible_2");
            yield return R124ClaimAllDrops(6f);
            yield return WaitReal(1.0f);
            R123FrameRecorder.Mark("credited_2");
            R123FrameRecorder.Stop();
            yield return WaitReal(0.4f);

            // clip 2: shop restock -> last goods sell out -> collect -> drop -> click -> funds
            yield return R123PanToCell(stall.x, stall.y, stall.w, stall.h, null, 3f);
            yield return R123SetSpeed(2);
            yield return WaitReal(0.3f);
            if (stall.shop_phase == 2) { yield return R124ClaimAllDrops(4f); yield return WaitReal(0.4f); }
            if (stall.shop_phase == 0)
            {
                yield return R123TapBody(stall.uid, 6f);
                yield return WaitReal(0.6f);
            }
            tw = Time.unscaledTime;
            while (stall.shop_phase == 1 && stall.lot_goods > 1.5 && Time.unscaledTime - tw < 90f) yield return null;
            yield return WaitReal(0.4f);
            string clip2 = Path.Combine(outDir, "frames_shop");
            R123FrameRecorder.Begin(clip2, 30, 86, 40f);
            yield return WaitReal(1.2f);
            R123FrameRecorder.Mark("ready");
            tw = Time.unscaledTime;
            while (stall.shop_phase == 1 && Time.unscaledTime - tw < 25f) yield return null;
            bool soldOut = stall.shop_phase == 2;
            R123FrameRecorder.Mark("soldout");
            yield return WaitReal(0.8f);
            yield return ShotWin("r124_shop_soldout.png");
            yield return WaitReal(0.5f);
            double fS = e.funds;
            yield return R123TapBody(stall.uid, 6f);
            yield return WaitReal(1.2f);
            R123FrameRecorder.Mark("drop_visible");
            yield return ShotWin("r124_shop_drop.png");
            yield return R124ClaimAllDrops(6f);
            yield return WaitReal(1.0f);
            R123FrameRecorder.Mark("credited");
            yield return WaitReal(0.8f);
            R123FrameRecorder.Stop();
            yield return WaitReal(0.4f);
            Check("r124 media shop sold out then collected via drop", soldOut && r124LastClaimOk && e.funds > fS + 0.01,
                "soldOut=" + soldOut + " phase=" + stall.shop_phase + " fundsΔ=" + (e.funds - fS).ToString("0.###") + " note=" + r124ClaimNote);

            // 05_shop image at sold-out with collect state: done via r124_shop_soldout.png shot above
            // 04_bonus: place a decoration near the house and open residence detail
            float dw0 = Time.unscaledTime;
            while (Time.unscaledTime - dw0 < 30f && (gm.CurrentState != GameState.Normal || (ui.dayIntro != null && ui.dayIntro.Visible)))
            {
                if (ui.dayIntro != null && ui.dayIntro.Visible && ui.dayIntro.Elapsed > 0.35f) ui.dayIntro.Skip();
                yield return null;
            }
            yield return WaitReal(0.8f);
            r3 = EconomyR3Runtime.Instance; e = r3 != null ? r3.engine : null; ui = R5MobileUI.Instance; gm = GameManager.Instance;
            if (e == null || ui == null) { Check("r124 media after day transition", false, "engine/ui lost"); yield break; }
            if (!e.by_uid.TryGetValue(house.uid, out house) || house == null) { Check("r124 media house after day transition", false, "uid=" + house.uid); yield break; }
            e.by_uid.TryGetValue(stall.uid, out stall);
            ui.touch.InjectMode = true;
            BuildingData deco = R5Data.DataFor("r61_pot_plants", false);
            int dx = -1, dy = -1;
            bool decoFound = deco != null && R123FindCell(deco, 0, false, out dx, out dy, (x, y) =>
            {
                int w = deco.width, h = deco.height;
                int gx = Mathf.Max(0, Mathf.Max(house.x - (x + w), x - (house.x + house.w)));
                int gy = Mathf.Max(0, Mathf.Max(house.y - (y + h), y - (house.y + house.h)));
                return gx + gy >= 1 && gx + gy <= 2;
            });
            bool decoPlaced = false;
            if (decoFound)
            {
                yield return R123StartCard("r61_pot_plants");
                if (ui.placement.CurrentMode == R5PlacementUi.Mode.Place)
                {
                    Vector2Int fp = ui.bm.PreviewFootprint;
                    var target = new Vector2Int(dx, dy);
                    yield return R123PanToCell(dx, dy, fp.x, fp.y, () => ui.bm.HasPreview && ui.bm.PreviewCell == target, 7f);
                    yield return null;
                    if (ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable)
                    {
                        int before = e.buildings.Count;
                        R123ClickAction("confirm");
                        yield return WaitReal(0.6f);
                        decoPlaced = e.buildings.Count == before + 1;
                    }
                }
                yield return R123CleanupPlacement();
            }
            Check("r124 media decoration placed near house", decoPlaced, "cell=" + dx + "," + dy + " toast=" + ui.LastToast);
            int decoUid = decoPlaced ? e.buildings[e.buildings.Count - 1].uid : -1;
            for (int ti = 0; ti < 6 && decoPlaced; ti++)
            {
                ER3Building db;
                if (!e.by_uid.TryGetValue(decoUid, out db) || db.state == 1) break;
                yield return R123TapBody(decoUid, 6f);
                yield return WaitReal(0.35f);
            }
            double bonusPct = 0; int bonusSrc = 0; int decoState = -1;
            if (decoPlaced)
            {
                ER3Building db;
                if (e.by_uid.TryGetValue(decoUid, out db)) decoState = db.state;
                e.EnsureComputed();
                var ex = e.ExplainBuilding(house.uid);
                object bo;
                if (ex != null && ex.TryGetValue("breakdown", out bo))
                {
                    var dmap = bo as Dictionary<string, double>;
                    if (dmap != null && dmap.ContainsKey("decor_pct")) bonusPct = dmap["decor_pct"];
                    else
                    {
                        var omap = bo as Dictionary<string, object>;
                        if (omap != null) bonusPct = J.Num(omap, "decor_pct");
                    }
                }
                foreach (var s in house.sources) if (s.key == "decor_bonus") bonusSrc++;
            }
            Check("r124 media decor bonus active on house", decoPlaced && decoState == 1 && bonusPct > 0.0005 && bonusSrc >= 1,
                "pct=" + bonusPct + " src=" + bonusSrc + " state=" + decoState + " uid=" + decoUid);
            yield return WaitReal(0.4f);
            bool detailOpen = false;
            {
                BuildingInstance hInst = r3.InstanceForUid(house.uid);
                Vector2 p;
                if (hInst != null && R123BodyPointFor(hInst, house, out p))
                {
                    if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
                    ui.touch.InjectMode = false;
                    ui.touch.InjectDown(95, p);
                    yield return WaitReal(0.75f);
                    ui.touch.InjectUp(95, p);
                    ui.touch.InjectMode = true;
                    yield return WaitReal(0.5f);
                    detailOpen = ui.detail.IsOpen && ui.detail.Uid == house.uid;
                }
            }
            Check("r124 media residence detail opens for bonus", detailOpen, "open=" + ui.detail.IsOpen + " uid=" + ui.detail.Uid);
            if (detailOpen && ui.detail.Panel != null)
            {
                yield return WaitReal(0.4f);
                R5DragScroll ds = ui.detail.Panel.GetComponentInChildren<R5DragScroll>(true);
                Debug.Log("[R124Media] detail scroll ds=" + (ds != null) + " max=" + (ds != null ? ds.MaxScroll : -1f) + " ch=" + (ds != null ? ds.contentH : -1f) + " vh=" + (ds != null ? ds.viewH : -1f));
                if (ds != null)
                {
                    RectTransform vp = (RectTransform)ds.transform;
                    Vector2 vc;
                    if (ui.RectCenterSafe(vp, out vc))
                    {
                        Vector2 p0 = ui.SafeToScreen(vc + new Vector2(0f, 100f * ui.Meta.u));
                        Vector2 p1 = ui.SafeToScreen(vc - new Vector2(0f, 180f * ui.Meta.u));
                        ui.touch.InjectMode = false;
                        ui.touch.InjectDown(96, p0);
                        for (int k = 1; k <= 12; k++)
                        {
                            ui.touch.InjectMove(96, Vector2.Lerp(p0, p1, k / 12f));
                            yield return null;
                        }
                        ui.touch.InjectUp(96, p1);
                        ui.touch.InjectMode = true;
                        yield return WaitReal(0.25f);
                    }
                    ds.ClampAndApply();
                    ds.scrollY = ds.MaxScroll;
                    ds.ClampAndApply();
                    Debug.Log("[R124Media] detail scroll after sy=" + ds.scrollY + " max=" + ds.MaxScroll);
                }
                yield return WaitFrames(3);
            }
            yield return R124ShotPng("r124_bonus_detail.png");
            if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.3f); }

            // 02_tasks: expanded quest panel with progress/reward/locate
            yield return R123SetSpeed(0);
            ui.questPanel.SetExpanded(true);
            yield return WaitReal(0.5f);
            Check("r124 media quest panel expanded", ui.questPanel.Visible && ui.questPanel.Expanded, "vis=" + ui.questPanel.Visible + " exp=" + ui.questPanel.Expanded + " q=" + ui.questPanel.CurrentQuestId);
            yield return R124ShotPng("r124_tasks_panel.png");
            yield return ShotWin("r124_tasks_screen.png");
            Debug.Log("[R124Media] done claims=" + r124Claims);
        }
    }
}
