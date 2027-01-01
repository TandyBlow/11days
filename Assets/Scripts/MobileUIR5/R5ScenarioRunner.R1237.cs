using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.3.7 scenarios: time control, residence income, settings UI, Kira, ocean, daily checkpoint.
    public partial class R5ScenarioRunner
    {
        private static string R1237Sha(string path)
        {
            if (!File.Exists(path)) return "";
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(path))
            {
                byte[] h = sha.ComputeHash(fs);
                var sb = new StringBuilder(h.Length * 2);
                foreach (byte b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private Vector2 R1237TroughPoint(R1237VolumeRow row, float frac)
        {
            RectTransform trough = R1236Field(row, "trough") as RectTransform;
            if (trough == null) return Vector2.zero;
            float w = trough.rect.width;
            return RectTransformUtility.WorldToScreenPoint(null, trough.TransformPoint(new Vector3(Mathf.Lerp(-w * 0.5f, w * 0.5f, frac), 0f, 0f)));
        }

        private static PointerEventData R1237Ped(Vector2 pos)
        {
            return new PointerEventData(EventSystem.current)
            {
                position = pos,
                button = PointerEventData.InputButton.Left,
            };
        }

        private static Button R1237ButtonByText(GameObject root, string text)
        {
            if (root == null) return null;
            foreach (Button b in root.GetComponentsInChildren<Button>(true))
            {
                TextMeshProUGUI t = b.GetComponentInChildren<TextMeshProUGUI>(true);
                if (t != null && t.text == text) return b;
            }
            return null;
        }

        private static string R1237JoinTexts(GameObject root)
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

        private IEnumerator R1237SkipIntro(R5MobileUI u)
        {
            if (u != null && u.dayIntro != null && u.dayIntro.Visible)
            {
                u.dayIntro.Skip();
                yield return WaitReal(0.35f);
            }
        }

        private IEnumerator RunR1237Time()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1237 time ready", gm != null && r3 != null && e != null && e.manual,
                "manual=" + (e != null && e.manual));
            if (gm == null || r3 == null || e == null) yield break;
            ui.touch.InjectMode = true;
            int[] speeds = new int[] { 1, 2, 0 };
            yield return PrepareDay(2);
            yield return WaitReal(0.5f);
            yield return R1237SkipIntro(ui);
            Check("r1237 time default 1x", R5TimeControl.SpeedIndex == 1 && Mathf.Abs(Time.timeScale - 1f) < 1e-4f && Mathf.Abs(R5TimeControl.Scale - 1f) < 1e-4f,
                "idx=" + R5TimeControl.SpeedIndex + " scale=" + R5TimeControl.Scale + " ts=" + Time.timeScale);
            Check("r1237 date top-left Day 2", R5Clock.DayName(gm.day) == "Day 2", R5Clock.DayName(gm.day));
            Rect r1242Date = default(Rect), r1242Res = default(Rect);
            bool hasDateRect = ui.topBar != null && ui.topBar.DateRect != null && ui.RectSafe(ui.topBar.DateRect, out r1242Date);
            bool hasResRect = ui.topBar != null && ui.topBar.ResourcesRect != null && ui.RectSafe(ui.topBar.ResourcesRect, out r1242Res);
            bool dateOverlap = hasDateRect && hasResRect && r1242Date.Overlaps(r1242Res);
            Check("r1242 date text matches and clear of resource bars",
                ui.topBar != null && ui.topBar.DayLabelText == "Day 2" && hasDateRect && hasResRect && !dateOverlap,
                "text=" + (ui.topBar != null ? ui.topBar.DayLabelText : "null") + " date=" + (hasDateRect ? r1242Date.ToString() : "?")
                + " res=" + (hasResRect ? r1242Res.ToString() : "?") + " overlap=" + dateOverlap);
            yield return ShotWin("time_1x_day2.png");

            double t0 = e.t;
            yield return WaitReal(1.2f);
            double d1 = e.t - t0;
            Check("r1237 1x engine advances", d1 > 0.7 && d1 < 1.9, "d=" + d1.ToString("0.00"));
            yield return ShotWin("time_1x_after.png");

            Component sComp = R1236Field(ui.topBar, "speedBtn") as Component;
            RectTransform sRt = sComp != null ? sComp.transform as RectTransform : null;
            Rect sr = default(Rect);
            bool sOk = ui.RectSafe(sRt, out sr);
            bool c1 = sOk && ClickPx("r1237-speed-1", ui.SafeToScreen(sr.center));
            yield return WaitReal(0.2f);
            Check("r1237 speed button click -> 2x", c1 && R5TimeControl.SpeedIndex == 2 && Mathf.Abs(R5TimeControl.Scale - 2f) < 1e-4f,
                "click=" + c1 + " idx=" + R5TimeControl.SpeedIndex);
            t0 = e.t;
            yield return WaitReal(1.2f);
            double d2 = e.t - t0;
            Check("r1237 2x faster than 1x", d2 > d1 * 1.4 && d2 < 3.4, "d1=" + d1.ToString("0.00") + " d2=" + d2.ToString("0.00"));
            yield return ShotWin("time_2x.png");
            // settings button exists and pause button removed
            Component gComp = R1236Field(ui.topBar, "settingsBtn") as Component;
            Check("r1237 top-right speed+settings only", sComp != null && gComp != null && R1236Field(ui.topBar, "pauseBtn") == null,
                "speed=" + (sComp != null) + " gear=" + (gComp != null) + " pause=" + (R1236Field(ui.topBar, "pauseBtn") != null));

            bool c2 = ClickPx("r1237-speed-2", ui.SafeToScreen(sr.center));
            yield return WaitReal(0.2f);
            Check("r1237 cycle 2x -> 0x", c2 && R5TimeControl.SpeedIndex == 0 && R5TimeControl.Scale == 0f && Mathf.Abs(Time.timeScale - 1f) < 1e-4f,
                "idx=" + R5TimeControl.SpeedIndex + " ts=" + Time.timeScale);
            double te = e.t, funds = e.funds; double timer = gm.DayTimeRemaining;
            yield return WaitReal(3.2f);
            Check("r1237 0x freezes engine time", Mathf.Abs((float)(e.t - te)) < 1e-4f, "dt=" + (e.t - te));
            Check("r1237 0x freezes day timer", Mathf.Abs((float)(gm.DayTimeRemaining - timer)) < 1e-3f, "dt=" + (gm.DayTimeRemaining - timer));
            Check("r1237 0x inventory and funds unchanged", Mathf.Abs((float)(e.funds - funds)) < 1e-6f && e.stock >= 0, "funds=" + e.funds);
            Check("r1237 0x not paused for actions", !ui.PausedNow);
            yield return ShotWin("time_0x.png");

            RectTransform gRt = gComp != null ? gComp.transform as RectTransform : null;
            Rect gr = default(Rect);
            bool gOk = ui.RectSafe(gRt, out gr);
            bool gClick = gOk && ClickPx("r1237-gear-0x", ui.SafeToScreen(gr.center));
            yield return WaitReal(0.4f);
            Check("r1237 gear click opens settings from 0x", gClick && OverlayPanels.SettingsVisible && R5TimeControl.SettingsOpen && ui.PausedNow,
                "click=" + gClick + " vis=" + OverlayPanels.SettingsVisible + " paused=" + ui.PausedNow);
            yield return BeginRt(rtW, rtH);
            yield return WaitFrames(2);
            yield return Grab("settings_from_0x.png");
            yield return EndRt();
            ui.HandleBack();
            yield return WaitReal(0.25f);
            Check("r1237 esc closes settings keeps 0x", !OverlayPanels.SettingsVisible && !R5TimeControl.SettingsOpen && R5TimeControl.SpeedIndex == 0 && R5TimeControl.Scale == 0f,
                "vis=" + OverlayPanels.SettingsVisible + " idx=" + R5TimeControl.SpeedIndex);

            ui.CycleSpeed();
            ui.CycleSpeed();
            yield return null;
            Check("r1237 cycle 0x -> 1x -> 2x", R5TimeControl.SpeedIndex == 2);
            ui.OpenSettings();
            yield return WaitReal(0.3f);
            te = e.t;
            yield return WaitReal(1.0f);
            Check("r1237 settings open stops sim at 2x", Mathf.Abs((float)(e.t - te)) < 1e-4f && R5TimeControl.Scale == 0f, "dt=" + (e.t - te));
            ui.HandleBack();
            yield return WaitReal(0.25f);
            Check("r1237 settings close restores 2x", R5TimeControl.SpeedIndex == 2 && Mathf.Abs(R5TimeControl.Scale - 2f) < 1e-4f,
                "idx=" + R5TimeControl.SpeedIndex);
            t0 = e.t;
            yield return WaitReal(0.8f);
            d2 = e.t - t0;
            Check("r1237 restored 2x advances", d2 > 0.9, "d=" + d2.ToString("0.00"));

            ui.CycleSpeed();
            yield return null;
            Check("r1237 cycle 2x -> 0x again", R5TimeControl.SpeedIndex == 0);
            te = e.t;
            ui.catalog.Open(0);
            yield return WaitReal(0.4f);
            Check("r1237 catalog opens at 0x", ui.catalog.IsOpen);
            yield return BeginRt(rtW, rtH);
            yield return WaitFrames(2);
            yield return Grab("time_0x_catalog.png");
            yield return EndRt();
            ui.catalog.Close();
            yield return WaitReal(0.25f);
            BuildingData hutData = R5Data.DataFor("harbor_hut", false);
            int hx = -1, hy = -1;
            bool found = hutData != null && R123FindCell(hutData, 0, false, out hx, out hy);
            Check("r1237 0x placement cell found", found);
            if (found)
            {
                yield return R123StartCard("harbor_hut");
                yield return R123PanToCell(hx, hy, hutData.width, hutData.height,
                    () => ui.bm.HasPreview && ui.bm.PreviewCell.x == hx && ui.bm.PreviewCell.y == hy);
                bool okPos = ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable;
                int nBefore = CountBuildings("harbor_hut");
                bool clicked = R123ClickAction("confirm");
                yield return WaitReal(0.5f);
                bool placedNow = CountBuildings("harbor_hut") == nBefore + 1;
                Check("r1237 0x placement works", okPos && clicked && placedNow,
                    "okPos=" + okPos + " clicked=" + clicked + " placed=" + placedNow + " toast=" + ui.LastToast);
                yield return R123CleanupPlacement();
                ER3Building fresh = null;
                foreach (ER3Building b in e.buildings) if (b.bid == "harbor_hut" && b.state == 0) { fresh = b; break; }
                if (fresh != null)
                {
                    for (int k = 0; k < 10 && fresh.state == 0; k++)
                    {
                        yield return R123TapBody(fresh.uid, 4f);
                        yield return WaitReal(0.55f);
                    }
                    Check("r1237 0x construction advances", fresh.state == 1,
                        "state=" + fresh.state + " stage=" + fresh.build_stage + "/" + fresh.build_stages + " why=" + r123TapWhy);
                }
                else Check("r1237 0x construction building", false, "no constructing hut");
            }
            Check("r1237 0x engine still frozen after actions", Mathf.Abs((float)(e.t - te)) < 1e-4f, "dt=" + (e.t - te));
            Debug.Log("[R1237Time] done speeds=" + string.Join(",", Array.ConvertAll(speeds, x => x.ToString())));
        }

        private IEnumerator RunR1237Residence()
        {
            Application.runInBackground = true;
            yield return DriveEntryFlow(false);
            yield return WaitActive(25f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            ui.touch.InjectMode = true;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1237 residence ready", gm != null && r3 != null && e != null && e.manual);
            if (e == null) yield break;
            e.EnsureComputed();
            ER3Building house = null;
            var resDiag = new StringBuilder();
            foreach (ER3Building b in e.buildings)
            {
                if (b.d.cat != "residence") continue;
                resDiag.Append(b.bid + ":s" + b.state + ":a" + (b.accessible ? 1 : 0) + " ");
                if (b.state == 1 && b.accessible && house == null) house = b;
            }
            Check("r1237 residence found", house != null, resDiag.ToString());
            if (house == null) yield break;
            if (R5TimeControl.SpeedIndex != 2) { ui.CycleSpeed(); yield return null; }
            Check("r1237 residence 2x", R5TimeControl.SpeedIndex == 2);
            float t0 = Time.unscaledTime;
            yield return R123WaitCond(() => house.income_ready, 18f);
            Check("r1237 residence first income ready", house.income_ready && house.pending_cycles == 1 && house.pending_income > 0.01,
                "ready=" + house.income_ready + " cycles=" + house.pending_cycles + " pending=" + house.pending_income.ToString("0.###") + " wait=" + (Time.unscaledTime - t0).ToString("0.0"));
            yield return ShotWin("residence_ready.png");
            double pending = house.pending_income;
            double nextAt = house.next_income_at;
            double f0 = e.funds;
            double pf0 = e.PendingAmount("funds");
            yield return R123TapBody(house.uid, 8f, true);
            yield return WaitReal(0.25f);
            bool dropCreated = r123TapWhy == "body" && !house.income_ready && house.pending_cycles == 0
                && Mathf.Abs((float)(e.funds - f0)) < 1e-6f && Mathf.Abs((float)(e.PendingAmount("funds") - pf0 - pending)) < 0.02f;
            Check("r1237 residence collect creates pending drop without instant funds", dropCreated,
                "why=" + r123TapWhy + " fundsΔ=" + (e.funds - f0).ToString("0.###") + " pendingΔ=" + (e.PendingAmount("funds") - pf0).ToString("0.###") + " want=" + pending.ToString("0.###"));
            yield return R124ClaimAllDrops(8f);
            Check("r1237 residence drop click credits pending funds", r124LastClaimOk && !e.HasPendingDrops && Mathf.Abs((float)(e.funds - f0 - pending)) < 0.05f,
                "ok=" + r124LastClaimOk + " gain=" + (e.funds - f0).ToString("0.###") + " pending=" + pending.ToString("0.###") + " note=" + r124ClaimNote);
            Check("r1237 residence collect keeps cycle progress", Mathf.Abs((float)(house.next_income_at - nextAt)) < 1e-6f,
                "nextAt=" + house.next_income_at + " was=" + nextAt);
            yield return ShotWin("residence_collected.png");
            double remain = nextAt - e.t;
            Check("r1237 residence early collect leaves partial cycle", remain > 0.2 && remain < 13.0, "remain=" + remain.ToString("0.0"));
            yield return R123WaitCond(() => house.income_ready, (float)(remain / 2.0) + 4f);
            Check("r1237 residence next income after remaining time", house.income_ready && house.pending_cycles == 1,
                "cycles=" + house.pending_cycles);
            yield return R123WaitCond(() => house.pending_cycles >= 3, 28f);
            Check("r1237 residence accumulates to capacity 3", house.pending_cycles == 3, "cycles=" + house.pending_cycles + " pending=" + house.pending_income.ToString("0.##"));
            double capPending = house.pending_income;
            yield return ShotWin("residence_capacity3.png");
            yield return WaitReal(15f);
            Check("r1237 residence stops at capacity", house.pending_cycles == 3 && Mathf.Abs((float)(house.pending_income - capPending)) < 1e-6f,
                "cycles=" + house.pending_cycles + " pending=" + house.pending_income.ToString("0.##"));
            f0 = e.funds;
            yield return R123TapBody(house.uid, 8f, true);
            yield return WaitReal(0.25f);
            bool hold3 = !house.income_ready && house.pending_cycles == 0 && Mathf.Abs((float)(e.funds - f0)) < 1e-6f && e.PendingAmount("funds") >= capPending - 0.05f;
            yield return R124ClaimAllDrops(8f);
            Check("r1237 residence collects all 3 units via drop", hold3 && r124LastClaimOk && Mathf.Abs((float)(e.funds - f0 - capPending)) < 0.05f,
                "hold=" + hold3 + " gain=" + (e.funds - f0).ToString("0.##") + " cap=" + capPending.ToString("0.##"));
            double fAfter = e.funds;
            yield return R123TapBody(house.uid, 6f);
            yield return WaitReal(0.3f);
            if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
            Check("r1237 residence repeated click no double pay", Mathf.Abs((float)(e.funds - fAfter)) < 1e-6f, "df=" + (e.funds - fAfter));
            Debug.Log("[R1237Residence] done uid=" + house.uid);
        }

        private IEnumerator RunR1237Settings()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            yield return PrepareDay(2);
            yield return WaitReal(0.4f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(1.6f);
            string savePath = SaveManager.GetSaveFilePath();
            string hashBefore = R1237Sha(savePath);
            bool existedBefore = File.Exists(savePath);
            Component gComp = R1236Field(ui.topBar, "settingsBtn") as Component;
            RectTransform gRt = gComp != null ? gComp.transform as RectTransform : null;
            Rect gr = default(Rect);
            bool gOk = ui.RectSafe(gRt, out gr);
            bool gClick = gOk && ClickPx("r1237-settings", ui.SafeToScreen(gr.center));
            yield return WaitReal(0.5f);
            Check("r1237 settings opens via gear", gClick && OverlayPanels.SettingsVisible && R5TimeControl.SettingsOpen && ui.PausedNow,
                "click=" + gClick + " vis=" + OverlayPanels.SettingsVisible);
            GameObject root = GameObject.Find("SettingsOverlay");
            Check("r1237 settings root exists", root != null);
            if (root == null) yield break;
            string joined = R1237JoinTexts(root);
            Check("r1237 settings title and buttons", joined.Contains("设置") && joined.Contains("继续游戏") && joined.Contains("回到主菜单"),
                joined.Substring(0, Mathf.Min(120, joined.Length)));
            Check("r1237 settings autosave hint", joined.Contains("每天结束时自动保存进度"));
            Check("r1237 settings removed economy data and old hint", !joined.Contains("经营数据") && !joined.Contains("拖动滑块调整音量"));
            Check("r1237 settings no default Unity Slider", root.GetComponentInChildren<Slider>(true) == null);
            R1237VolumeRow[] rows = root.GetComponentsInChildren<R1237VolumeRow>(true);
            R1237MuteButton[] mutes = root.GetComponentsInChildren<R1237MuteButton>(true);
            Check("r1237 settings four volume rows and mute buttons", rows.Length == 4 && mutes.Length == 4,
                "rows=" + rows.Length + " mutes=" + mutes.Length);
            Array.Sort(rows, (a, b) => a.channel.CompareTo(b.channel));
            Transform panelBg = root.transform.Find("SettingsPanel/Bg");
            Image panelImg = panelBg != null ? panelBg.GetComponent<Image>() : null;
            Check("r1241 settings formal panel sprite", panelImg != null && panelImg.sprite != null && panelImg.sprite.name == "settings_panel"
                && panelImg.preserveAspect && panelImg.type == Image.Type.Simple,
                panelImg != null && panelImg.sprite != null ? panelImg.sprite.name + ":" + panelImg.type + ":" + panelImg.preserveAspect : "null");
            if (rows.Length > 0)
            {
                Transform tr0 = rows[0].transform.Find("Trough");
                Image trackImg = tr0 != null && tr0.Find("Track") != null ? tr0.Find("Track").GetComponent<Image>() : null;
                Image knobImg = tr0 != null && tr0.Find("Knob") != null ? tr0.Find("Knob").GetComponent<Image>() : null;
                Image waterImg = tr0 != null && tr0.Find("Water") != null ? tr0.Find("Water").GetComponent<Image>() : null;
                Image hitImg = tr0 != null && tr0.Find("Hit") != null ? tr0.Find("Hit").GetComponent<Image>() : null;
                float kw = knobImg != null ? knobImg.rectTransform.rect.width : 0f;
                float kh = knobImg != null ? knobImg.rectTransform.rect.height : 0f;
                float th = trackImg != null ? trackImg.rectTransform.rect.height : 0f;
                bool formal = trackImg != null && trackImg.sprite != null && trackImg.sprite.name == "settings_track"
                    && knobImg != null && knobImg.sprite != null && knobImg.sprite.name == "settings_knob" && knobImg.preserveAspect
                    && Mathf.Abs(kw - kh) < 0.5f && th > 1f && Mathf.Abs(kw / th - 1.3f) < 0.05f
                    && hitImg != null && hitImg.rectTransform.rect.width > kw + 40f && hitImg.rectTransform.rect.height > kh;
                string wsh = waterImg != null && waterImg.material != null && waterImg.material.shader != null ? waterImg.material.shader.name : "none";
                Check("r1241 settings row formal track/knob/hit + water shader", formal && wsh == "R1237/WaterFill",
                    "formal=" + formal + " track=" + (trackImg != null && trackImg.sprite != null ? trackImg.sprite.name : "null")
                    + " knob=" + (knobImg != null && knobImg.sprite != null ? knobImg.sprite.name : "null")
                    + " kw=" + kw + " kh=" + kh + " th=" + th + " shader=" + wsh);
            }
            yield return WaitReal(0.5f);
            yield return BeginRt(rtW, rtH);
            yield return WaitFrames(2);
            yield return Grab("settings_open.png");
            yield return EndRt();
            if (rows.Length > 0)
            {
                R1237VolumeRow row = rows[0];
                bool hitOk = false;
                Vector2 p85 = R1237TroughPoint(row, 0.85f);
                PointerEventData pd = R1237Ped(p85);
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pd, hits);
                foreach (RaycastResult h in hits) if (h.gameObject != null && h.gameObject.name == "Hit") { hitOk = true; break; }
                Check("r1237 settings trough raycast reachable", hitOk, "hits=" + hits.Count);
                Vector2 p40 = R1237TroughPoint(row, 0.4f);
                row.OnPointerDown(R1237Ped(p40));
                row.OnPointerUp(R1237Ped(p40));
                yield return WaitReal(0.1f);
                float before = AudioManager.GetChannelVolume(0);
                row.OnPointerDown(R1237Ped(p40));
                for (int k = 1; k <= 5; k++) { Vector2 p = R1237TroughPoint(row, Mathf.Lerp(0.4f, 0.85f, k / 5f)); row.OnDrag(R1237Ped(p)); yield return null; }
                row.OnPointerUp(R1237Ped(p85));
                yield return WaitReal(0.15f);
                float after = AudioManager.GetChannelVolume(0);
                Check("r1237 volume drag right raises water", Mathf.Abs(after - 0.85f) < 0.08f && after > before + 0.2f, "before=" + before + " after=" + after);
                PlayerPrefs.Save();
                yield return BeginRt(rtW, rtH);
                yield return WaitFrames(2);
                yield return Grab("settings_water_85.png");
                yield return EndRt();
                // fast left swipe: droplets spawn in row mask
                row.OnPointerDown(R1237Ped(p85));
                Vector2 prev = p85;
                for (int k = 1; k <= 6; k++)
                {
                    Vector2 p = R1237TroughPoint(row, Mathf.Lerp(0.85f, 0.15f, k / 6f));
                    row.OnDrag(R1237Ped(p));
                    prev = p;
                    yield return null;
                }
                row.OnPointerUp(R1237Ped(prev));
                int activeDrops = 0;
                R1237DropletLayer drops = R1236Field(row, "droplets") as R1237DropletLayer;
                if (drops != null)
                    foreach (Transform t in drops.transform) if (t.gameObject.activeSelf) activeDrops++;
                Check("r1237 fast left swipe spawns droplets", activeDrops > 0, "drops=" + activeDrops);
                yield return BeginRt(rtW, rtH);
                yield return WaitFrames(2);
                yield return Grab("settings_droplets.png");
                yield return EndRt();
                float low = AudioManager.GetChannelVolume(0);
                Check("r1237 volume drag left drains water", Mathf.Abs(low - 0.15f) < 0.08f, "low=" + low);
                // left boundary
                row.OnPointerDown(R1237Ped(R1237TroughPoint(row, 0f)));
                row.OnPointerUp(R1237Ped(R1237TroughPoint(row, 0f)));
                yield return WaitReal(0.1f);
                Check("r1237 volume 0% boundary", AudioManager.GetChannelVolume(0) <= 0.001f, "v=" + AudioManager.GetChannelVolume(0));
                TextMeshProUGUI valLabel = row.transform.Find("Value") != null ? row.transform.Find("Value").GetComponent<TextMeshProUGUI>() : null;
                Check("r1241 settings percent label 0%", valLabel != null && valLabel.text == "0%", valLabel != null ? valLabel.text : "null");
                yield return BeginRt(rtW, rtH);
                yield return WaitFrames(2);
                yield return Grab("settings_water_0.png");
                yield return EndRt();
                // restore 100% boundary
                Vector2 p100 = R1237TroughPoint(row, 1f);
                row.OnPointerDown(R1237Ped(p100));
                row.OnPointerUp(R1237Ped(p100));
                yield return WaitReal(0.1f);
                Check("r1237 volume 100% boundary", AudioManager.GetChannelVolume(0) >= 0.999f, "v=" + AudioManager.GetChannelVolume(0));
                Check("r1241 settings percent label 100%", valLabel != null && valLabel.text == "100%", valLabel != null ? valLabel.text : "null");
                yield return BeginRt(rtW, rtH);
                yield return WaitFrames(2);
                yield return Grab("settings_water_100.png");
                yield return EndRt();
                float[] seq = { 0.2f, 0.5f, 0.9f };
                for (int si = 0; si < seq.Length; si++)
                {
                    float target = seq[si];
                    Vector2 sp = R1237TroughPoint(row, target);
                    row.OnPointerDown(R1237Ped(sp));
                    row.OnPointerUp(R1237Ped(sp));
                    yield return WaitReal(0.08f);
                    string expect = Mathf.RoundToInt(target * 100f) + "%";
                    float tv = AudioManager.GetChannelVolume(0);
                    float pv = PlayerPrefs.GetFloat(AudioManager.KeyMaster, -1f);
                    Check("r1241 settings percent " + expect, valLabel != null && valLabel.text == expect && Mathf.Abs(tv - target) < 0.03f && Mathf.Abs(pv - target) < 0.03f,
                        "label=" + (valLabel != null ? valLabel.text : "null") + " audio=" + tv + " pref=" + pv);
                }
                row.OnPointerDown(R1237Ped(R1237TroughPoint(row, 0.6f)));
                row.OnPointerUp(R1237Ped(R1237TroughPoint(row, 0.6f)));
                yield return WaitReal(0.1f);
            }
            if (mutes.Length > 0)
            {
                R1237MuteButton mb = mutes[0];
                bool m0 = AudioManager.IsMuted(0);
                Sprite s0 = mb.glyph != null ? mb.glyph.sprite : null;
                Color c0 = mb.glyph != null ? mb.glyph.color : Color.white;
                float v0 = AudioManager.GetChannelVolume(0);
                PointerEventData cd = R1237Ped(Vector2.zero);
                mb.OnPointerClick(cd);
                yield return WaitReal(0.1f);
                bool m1 = AudioManager.IsMuted(0);
                Sprite s1 = mb.glyph != null ? mb.glyph.sprite : null;
                Color c1 = mb.glyph != null ? mb.glyph.color : Color.white;
                bool iconChanged = s1 != null && (s1 != s0 || c1 != c0);
                Check("r1237 mute toggles and keeps volume", m1 != m0 && Mathf.Abs(AudioManager.GetChannelVolume(0) - v0) < 1e-4f && iconChanged,
                    "before=" + m0 + " after=" + m1 + " v=" + AudioManager.GetChannelVolume(0) + " sprite=" + (s0 != s1) + " color=" + (c0 != c1));
                mb.OnPointerClick(cd);
                yield return WaitReal(0.1f);
                Check("r1237 unmute restores", AudioManager.IsMuted(0) == m0 && Mathf.Abs(AudioManager.GetChannelVolume(0) - v0) < 1e-4f);
            }
            // animations run at 0x
            ui.HandleBack();
            yield return WaitReal(0.25f);
            Check("r1237 settings closes with back", !OverlayPanels.SettingsVisible);
            ui.CycleSpeed();
            ui.CycleSpeed();
            yield return null;
            Check("r1237 settings scenario at 0x", R5TimeControl.SpeedIndex == 0 && Mathf.Abs(Time.timeScale - 1f) < 1e-4f);
            ui.OpenSettings();
            yield return WaitReal(0.35f);
            Check("r1237 settings opens at 0x", OverlayPanels.SettingsVisible && R5TimeControl.Scale == 0f && Mathf.Abs(Time.timeScale - 1f) < 1e-4f);
            yield return BeginRt(rtW, rtH);
            yield return WaitFrames(2);
            yield return Grab("settings_at_0x.png");
            yield return EndRt();
            // quit confirm cancel keeps state
            GameObject root2 = GameObject.Find("SettingsOverlay");
            Transform water0 = root2 != null ? root2.transform.Find("SettingsPanel/Body/总音量_Row/Trough/Water") : null;
            Image waterImg0 = water0 != null ? water0.GetComponent<Image>() : null;
            float tu = waterImg0 != null && waterImg0.material != null && waterImg0.material.HasProperty("_TimeU") ? waterImg0.material.GetFloat("_TimeU") : -1f;
            Check("r1241 settings water animates with unscaled time at 0x", waterImg0 != null && Mathf.Abs(tu - Time.unscaledTime) < 0.5f,
                "t=" + tu + " unscaled=" + Time.unscaledTime);
            Button backBtn = R1237ButtonByText(root2, "回到主菜单");
            Check("r1237 settings back-to-menu button", backBtn != null);
            if (backBtn != null)
            {
                backBtn.onClick.Invoke();
                yield return WaitReal(0.2f);
                string confirmTexts = R1237JoinTexts(root2);
                Check("r1237 quit confirm text and buttons", confirmTexts.Contains("您当天的经营将会回退。") && confirmTexts.Contains("取消") && confirmTexts.Contains("确认返回"));
                yield return BeginRt(rtW, rtH);
                yield return WaitFrames(2);
                yield return Grab("settings_quit_confirm.png");
                yield return EndRt();
                Button cancelBtn = R1237ButtonByText(root2, "取消");
                Check("r1237 quit confirm cancel exists", cancelBtn != null);
                if (cancelBtn != null)
                {
                    cancelBtn.onClick.Invoke();
                    yield return WaitReal(0.2f);
                    Check("r1237 cancel keeps game and settings", OverlayPanels.SettingsVisible && GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Normal
                        && R5TimeControl.SettingsOpen && R5TimeControl.SpeedIndex == 0);
                    backBtn = R1237ButtonByText(root2, "回到主菜单");
                }
                if (backBtn != null) backBtn.onClick.Invoke();
                yield return WaitReal(0.2f);
                Button okBtn = R1237ButtonByText(root2, "确认返回");
                Check("r1237 quit confirm ok exists", okBtn != null);
                if (okBtn != null)
                {
                    okBtn.onClick.Invoke();
                    float tw = Time.unscaledTime;
                    while (SceneManager.GetActiveScene().name != "MainMenu_Waterline" && Time.unscaledTime - tw < 12f) yield return null;
                    Check("r1237 confirm returns to main menu", SceneManager.GetActiveScene().name == "MainMenu_Waterline", SceneManager.GetActiveScene().name);
                    string hashAfter = R1237Sha(savePath);
                    Check("r1237 quit to menu writes no mid-day save", existedBefore == File.Exists(savePath) && hashBefore == hashAfter,
                        "existed=" + existedBefore + "->" + File.Exists(savePath) + " hash=" + hashBefore + "->" + hashAfter);
                }
            }
            Debug.Log("[R1237Settings] done");
        }

        private IEnumerator RunR1237Kira()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            yield return PrepareDay(2);
            yield return WaitReal(0.4f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            Check("r1237 kira panel closed api", !ui.kira.PanelOpen);
            ui.kira.TogglePanel();
            yield return WaitReal(0.1f);
            Check("r1237 kira toggle does nothing", !ui.kira.PanelOpen && GameObject.Find("KiraPanel") == null);
            ui.kira.ShowBubble("今天的海风很舒服，岛上的大家都在忙着自己的事情；先把新店门口的路接好，再多开几家住宅，收入就会慢慢涨起来。", "idle", true, 3.5f);
            yield return WaitReal(0.4f);
            Check("r1237 kira normal bubble visible", ui.kira.BubbleVisible, "text=" + ui.kira.BubbleText);
            yield return ShotWin("kira_bubble.png");
            var bounds = ui.CollectLayoutBounds();
            Rect bb = default(Rect), av = default(Rect);
            bool hasB = false, hasA = false, hitOverlap = false;
            string overlapKey = "";
            foreach (var kv in bounds)
            {
                if (kv.Key == "kira.bubble") { bb = kv.Value; hasB = true; }
                if (kv.Key == "kira.avatar") { av = kv.Value; hasA = true; }
            }
            foreach (var kv in bounds)
            {
                if (kv.Key == "kira.bubble" || kv.Key == "kira.avatar" || kv.Key.StartsWith("kira.")) continue;
                if (kv.Value.Overlaps(bb) && kv.Value.width * kv.Value.height > 100f) { hitOverlap = true; overlapKey = kv.Key; }
            }
            Check("r1237 kira bubble layout clear", hasB && hasA && !bb.Overlaps(av) && !hitOverlap,
                "b=" + bb + " avatar=" + av + " overlap=" + overlapKey);
            string kiraMsg = "今天的海风很舒服，岛上的大家都在忙着自己的事情；先把新店门口的路接好，再多开几家住宅，收入就会慢慢涨起来。";
            yield return WaitReal(3.8f);
            Check("r1237 kira bubble auto dismiss", !ui.kira.BubbleVisible || ui.kira.BubbleText != kiraMsg,
                "vis=" + ui.kira.BubbleVisible + " text=" + ui.kira.BubbleText);
            bool anySpoiler = false, anyNgOnly = false, foundNg = false;
            int firstCount = 0, ngCount = 0;
            foreach (string cat in R5Data.Categories)
            {
                foreach (R5CatalogItem it in R5Data.CatalogItems(cat, true, false))
                {
                    firstCount++;
                    if (it.id == "heart_of_sea") anySpoiler = true;
                    if (it.ngOnly) anyNgOnly = true;
                }
                foreach (R5CatalogItem it in R5Data.CatalogItems(cat, true, true))
                {
                    ngCount++;
                    if (it.id == "heart_of_sea") foundNg = true;
                }
            }
            Check("r1237 catalog first playthrough hides heart_of_sea and ngOnly", !anySpoiler && !anyNgOnly, "items=" + firstCount);
            Check("r1237 catalog ngplus keeps heart_of_sea", foundNg, "ng items=" + ngCount);
            bool uiSpoiler = false;
            int cardTotal = 0;
            for (int c = 0; c < 6; c++)
            {
                ui.catalog.Close();
                yield return WaitReal(0.1f);
                ui.catalog.Open(c);
                yield return WaitReal(0.3f);
                for (int i = 0; i < ui.catalog.CardCount; i++)
                {
                    string id; bool unlocked; double cost;
                    if (ui.catalog.TryGetCardItem(i, out id, out unlocked, out cost))
                    {
                        cardTotal++;
                        if (id == "heart_of_sea") uiSpoiler = true;
                    }
                }
                if (c == 3)
                {
                    yield return BeginRt(rtW, rtH);
                    yield return WaitFrames(2);
                    yield return Grab("catalog_public_first_playthrough.png");
                    yield return EndRt();
                }
            }
            ui.catalog.Close();
            Check("r1237 catalog UI has no heart_of_sea card", !uiSpoiler && cardTotal > 0, "cards=" + cardTotal);
            Debug.Log("[R1237Kira] done cards=" + cardTotal + " ng=" + ngCount);
        }

        private IEnumerator RunR1237Ocean()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            yield return StageTown();
            yield return WaitActive(40f);
            yield return PrepareDay(6);
            yield return WaitReal(0.5f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(1.5f);
            GameObject island = GameObject.Find("island_draw_1");
            SpriteRenderer sr = island != null ? island.GetComponent<SpriteRenderer>() : null;
            string shaderName = sr != null && sr.sharedMaterial != null && sr.sharedMaterial.shader != null ? sr.sharedMaterial.shader.name : "none";
            Check("r1237 ocean sea shader applied", sr != null && shaderName.Contains("IslandSea"), shaderName);
            GameObject bd = GameObject.Find("OceanBackdropR52");
            Check("r1237 ocean backdrop present", bd != null, bd != null ? bd.name : "null");
            for (int k = 0; k < 3 && R5TimeControl.SpeedIndex != 0; k++) { ui.CycleSpeed(); yield return null; }
            Check("r1237 ocean scenario at 0x", R5TimeControl.SpeedIndex == 0 && R5TimeControl.Scale == 0f, "idx=" + R5TimeControl.SpeedIndex);
            yield return WaitReal(0.5f);
            yield return ShotWin("ocean_0x_t0.png");
            yield return WaitReal(6.0f);
            yield return ShotWin("ocean_0x_t6.png");
            // 1x two frames same camera
            ui.CycleSpeed();
            yield return WaitReal(0.5f);
            yield return ShotWin("ocean_1x_t0.png");
            yield return WaitReal(6.0f);
            yield return ShotWin("ocean_1x_t6.png");
            // pan to map edge, check both backdrops still aligned
            if (ui.CameraCtrl != null)
            {
                ui.CameraCtrl.ExternalPanByWorld(new Vector3(9f, 5f, 0f));
                yield return WaitReal(0.5f);
                yield return ShotWin("ocean_edge_t0.png");
                yield return WaitReal(4.0f);
                yield return ShotWin("ocean_edge_t4.png");
                ui.CameraCtrl.ExternalPanByWorld(new Vector3(-9f, -5f, 0f));
                yield return WaitReal(0.3f);
            }
            Debug.Log("[R1237Ocean] done shader=" + shaderName);
        }

        private IEnumerator RunR1237Save1()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1237 save1 new game day1", gm != null && r3 != null && e != null && gm.day == 1 && gm.CurrentState == GameState.Normal,
                gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "gm null");
            if (gm == null || e == null) yield break;
            string savePath = SaveManager.GetSaveFilePath();
            string saveDir = Path.GetDirectoryName(savePath);
            Check("r1237 save1 no save before day end", !File.Exists(savePath) && !SaveManager.HasSaveData());
            gm.SaveIfPlaying();
            gm.SaveGameState();
            yield return null;
            Check("r1237 save1 mid-day save calls skipped", !File.Exists(savePath));
            FieldInfo dtField = typeof(GameManager).GetField("dayTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            dtField.SetValue(gm, 0.25f);
            float tw = Time.unscaledTime;
            yield return R123WaitCond(() => gm.day == 2 && gm.CurrentState == GameState.Normal, 25f);
            yield return R123WaitCond(() => File.Exists(savePath), 5f);
            Check("r1237 save1 day end writes checkpoint", gm.day == 2 && File.Exists(savePath), "day=" + gm.day + " exists=" + File.Exists(savePath));
            SaveData sd = SaveManager.LoadGame();
            Check("r1237 save1 checkpoint fields", sd != null && sd.version >= 5 && sd.checkpoint && sd.completedDay == 1 && sd.resumeDay == 2 && sd.day == 2,
                sd != null ? ("v=" + sd.version + " cp=" + sd.checkpoint + " completed=" + sd.completedDay + " resume=" + sd.resumeDay + " day=" + sd.day) : "null");
            string hash0 = R1237Sha(savePath);
            int buildings0 = e.buildings.Count;
            double funds0 = e.funds;
            string trace0 = File.Exists(SaveManager.GetTraceFilePath()) ? File.ReadAllText(SaveManager.GetTraceFilePath()) : "";
            Check("r1237 save1 trace logs day-end write", trace0.Contains("day-end-day1") && trace0.Contains("day-end-day1") == true);
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.3f);
            // mid-day change after checkpoint
            BuildingData hutData = R5Data.DataFor("harbor_hut", false);
            int hx = -1, hy = -1;
            bool found = hutData != null && R123FindCell(hutData, 0, false, out hx, out hy);
            int uid = found ? TrySpawn("harbor_hut", hx, hy) : -1;
            yield return WaitReal(0.3f);
            int buildings1 = e.buildings.Count;
            double funds1 = e.funds;
            Check("r1237 save1 mid-day building added", uid >= 0 && buildings1 == buildings0 + 1, "uid=" + uid + " n=" + buildings0 + "->" + buildings1);
            gm.SaveIfPlaying();
            gm.SaveGameState();
            yield return WaitReal(0.4f);
            string hash1 = R1237Sha(savePath);
            Check("r1237 save1 mid-day actions do not rewrite checkpoint", hash1 == hash0, "hash " + hash0 + " -> " + hash1);
            var info = new Dictionary<string, object>
            {
                ["save_path"] = savePath, ["save_sha256"] = hash0, ["completed_day"] = 1, ["resume_day"] = 2,
                ["buildings_saved"] = buildings0, ["buildings_after_midday"] = buildings1,
                ["funds_saved"] = funds0, ["funds_after_midday"] = funds1, ["mid_uid"] = uid,
                ["trace"] = trace0.Replace("\r", "").Split('\n'),
            };
            try { File.WriteAllText(Path.Combine(saveDir, "r1237_phase1.json"), TinyJson(info), new UTF8Encoding(false)); } catch (Exception ex) { Debug.LogWarning("[R1237Save] phase1 json " + ex.Message); }
            Debug.Log("[R1237Save1] done hash=" + hash0 + " b=" + buildings0 + "->" + buildings1 + " f=" + funds0 + "->" + funds1);
            yield return WaitReal(0.3f);
        }

        private static string TinyJson(Dictionary<string, object> d)
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            bool first = true;
            foreach (var kv in d)
            {
                if (!first) sb.Append(",\n");
                first = false;
                sb.Append("  \"").Append(kv.Key).Append("\": ");
                if (kv.Value is string s) sb.Append("\"").Append(s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "")).Append("\"");
                else if (kv.Value is string[] arr)
                {
                    sb.Append("[");
                    for (int i = 0; i < arr.Length; i++) { if (i > 0) sb.Append(", "); sb.Append("\"").Append(arr[i].Replace("\"", "'")).Append("\""); }
                    sb.Append("]");
                }
                else if (kv.Value is double dv) sb.Append(dv.ToString("0.###", CultureInfo.InvariantCulture));
                else sb.Append(Convert.ToString(kv.Value, CultureInfo.InvariantCulture));
            }
            sb.Append("\n}\n");
            return sb.ToString();
        }

        private IEnumerator RunR1237Save2()
        {
            Application.runInBackground = true;
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 40f);
            yield return WaitReal(1.6f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1237 save2 reaches main menu", ctrl != null && SceneManager.GetActiveScene().name == "MainMenu_Waterline", SceneManager.GetActiveScene().name);
            if (ctrl == null) yield break;
            string savePath = SaveManager.GetSaveFilePath();
            string saveDir = Path.GetDirectoryName(savePath);
            string phasePath = Path.Combine(saveDir, "r1237_phase1.json");
            string phase = File.Exists(phasePath) ? File.ReadAllText(phasePath) : "";
            string hashNow = R1237Sha(savePath);
            SaveData sd = SaveManager.LoadGame();
            Check("r1237 save2 checkpoint intact after exit", sd != null && sd.checkpoint && sd.completedDay == 1 && sd.resumeDay == 2,
                sd != null ? ("cp=" + sd.checkpoint + " completed=" + sd.completedDay + " resume=" + sd.resumeDay) : "null");
            Check("r1237 save2 quit did not overwrite save", phase.Contains(hashNow) && hashNow.Length > 0, "hash=" + hashNow);
            bool contVis = false;
            try { contVis = (bool)F9Prop(ctrl, "ContinueVisible"); } catch { }
            Check("r1237 save2 continue visible", contVis);
            object wb = F9CallRet(ctrl, "ButtonRef", 0);
            Button cb = wb != null ? F9Prop(wb, "Button") as Button : null;
            Check("r1237 save2 continue button found", cb != null);
            if (cb != null)
            {
                bool ok = F9ClickButton(cb, "r1237-continue");
                if (!ok) { cb.onClick.Invoke(); Debug.Log("[R1237Save2] continue fallback onClick"); }
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene", 30f);
            yield return WaitReal(0.5f);
            float tw = Time.unscaledTime;
            R5MobileUI u = null;
            while (Time.unscaledTime - tw < 25f)
            {
                u = R5MobileUI.Instance;
                if (u != null && u.Active && u.Built) break;
                yield return null;
            }
            yield return WaitReal(0.3f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1237 save2 continue enters game", gm != null && r3 != null && e != null, SceneManager.GetActiveScene().name);
            if (gm == null || e == null) yield break;
            bool introShown = u != null && u.dayIntro != null && u.dayIntro.Visible;
            Check("r1237 save2 resumes Day 2 with day intro", gm.day == 2 && gm.CurrentState == GameState.Normal && introShown,
                "day=" + gm.day + " state=" + gm.CurrentState + " intro=" + introShown);
            double remain = gm.DayTimeRemaining;
            Check("r1237 save2 day timer starts full", remain > gm.dayDuration - 2f, "remain=" + remain + " dur=" + gm.dayDuration);
            Check("r1237 save2 no duplicate settlement income", Mathf.Abs((float)(e.funds - ParseNum(phase, "funds_saved"))) < 0.5f, "funds=" + e.funds.ToString("0.##") + " saved=" + ParseNum(phase, "funds_saved").ToString("0.##"));
            Check("r1237 save2 mid-day building gone", e.buildings.Count == (int)ParseNum(phase, "buildings_saved"),
                "count=" + e.buildings.Count + " saved=" + ParseNum(phase, "buildings_saved").ToString("0"));
            yield return WaitReal(0.2f);
            yield return ShotWin("save_continue_day2.png");
            if (u != null && u.dayIntro != null && u.dayIntro.Visible) { u.dayIntro.Skip(); yield return WaitReal(0.5f); }
            yield return ShotWin("save_continue_day2_running.png");
            var info = new Dictionary<string, object>
            {
                ["scene"] = SceneManager.GetActiveScene().name, ["day"] = gm.day, ["funds"] = e.funds,
                ["buildings"] = e.buildings.Count, ["mid_uid_present"] = e.by_uid.ContainsKey((int)ParseNum(phase, "mid_uid")),
                ["day_timer_remaining"] = remain, ["intro_shown"] = introShown, ["save_sha256"] = hashNow,
            };
            try { File.WriteAllText(Path.Combine(outDir, "phase2_info.json"), TinyJson(info), new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1237Save2] done day=" + gm.day + " funds=" + e.funds + " buildings=" + e.buildings.Count);
        }


        private IEnumerator RunR1237TapeUi()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            yield return PrepareDay(2);
            yield return WaitReal(0.4f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(1.0f);
            yield return BeginRt(1600, 900);
            yield return WaitReal(1.0f);
            float t0 = Time.unscaledTime;
            var marks = new List<string>();
            marks.Add("start,0.00");
            ui.CycleSpeed();
            yield return WaitReal(1.6f);
            marks.Add("2x," + (Time.unscaledTime - t0).ToString("0.00", CultureInfo.InvariantCulture));
            ui.CycleSpeed();
            yield return WaitReal(2.0f);
            marks.Add("0x," + (Time.unscaledTime - t0).ToString("0.00", CultureInfo.InvariantCulture));
            ui.OpenSettings();
            yield return WaitReal(0.9f);
            marks.Add("settings_open," + (Time.unscaledTime - t0).ToString("0.00", CultureInfo.InvariantCulture));
            GameObject root = GameObject.Find("SettingsOverlay");
            R1237VolumeRow row = root != null ? root.GetComponentInChildren<R1237VolumeRow>(true) : null;
            if (row != null)
            {
                Vector2 p20 = R1237TroughPoint(row, 0.2f);
                row.OnPointerDown(R1237Ped(p20));
                row.OnPointerUp(R1237Ped(p20));
                yield return WaitReal(0.4f);
                row.OnPointerDown(R1237Ped(p20));
                for (int k = 1; k <= 12; k++)
                {
                    row.OnDrag(R1237Ped(R1237TroughPoint(row, Mathf.Lerp(0.2f, 0.82f, k / 12f))));
                    yield return WaitReal(0.08f);
                }
                row.OnPointerUp(R1237Ped(R1237TroughPoint(row, 0.82f)));
                yield return WaitReal(0.5f);
                row.OnPointerDown(R1237Ped(R1237TroughPoint(row, 0.82f)));
                for (int k = 1; k <= 4; k++)
                {
                    row.OnDrag(R1237Ped(R1237TroughPoint(row, Mathf.Lerp(0.82f, 0.2f, k / 4f))));
                    yield return WaitReal(0.05f);
                }
                row.OnPointerUp(R1237Ped(R1237TroughPoint(row, 0.2f)));
                yield return WaitReal(0.9f);
                marks.Add("water_done," + (Time.unscaledTime - t0).ToString("0.00", CultureInfo.InvariantCulture));
            }
            R1237MuteButton mb = root != null ? root.GetComponentInChildren<R1237MuteButton>(true) : null;
            if (mb != null)
            {
                mb.OnPointerClick(R1237Ped(Vector2.zero));
                yield return WaitReal(0.6f);
                mb.OnPointerClick(R1237Ped(Vector2.zero));
                yield return WaitReal(0.4f);
            }
            Button back = R1237ButtonByText(root, "回到主菜单");
            if (back != null)
            {
                back.onClick.Invoke();
                yield return WaitReal(1.2f);
                Button cancel = R1237ButtonByText(root, "取消");
                if (cancel != null) cancel.onClick.Invoke();
                yield return WaitReal(0.8f);
            }
            marks.Add("settings_done," + (Time.unscaledTime - t0).ToString("0.00", CultureInfo.InvariantCulture));
            Button cont = R1237ButtonByText(root, "继续游戏");
            if (cont != null) cont.onClick.Invoke(); else ui.HandleBack();
            yield return WaitReal(0.6f);
            marks.Add("closed," + (Time.unscaledTime - t0).ToString("0.00", CultureInfo.InvariantCulture));
            ui.kira.ShowBubble("今天的海风很舒服，岛上的大家都在忙着自己的事情；先把新店门口的路接好，再多开几家住宅。", "idle", true, 3.2f);
            yield return WaitReal(3.6f);
            marks.Add("kira_done," + (Time.unscaledTime - t0).ToString("0.00", CultureInfo.InvariantCulture));
            yield return EndRt();
            try { File.WriteAllText(Path.Combine(outDir, "tape_ui_marks.csv"), string.Join("\n", marks.ToArray()) + "\n", new UTF8Encoding(false)); } catch { }
            Check("r1237 tape ui finished", true);
        }

        private IEnumerator RunR1237TapeSea()
        {
            Application.runInBackground = true;
            yield return WaitActive(40f);
            yield return StageTown();
            yield return WaitActive(40f);
            yield return PrepareDay(6);
            yield return WaitReal(0.4f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(1.2f);
            yield return BeginRt(1600, 900);
            yield return WaitReal(1.5f);
            yield return WaitReal(8.5f);
            for (int k = 0; k < 3 && R5TimeControl.SpeedIndex != 0; k++) { ui.CycleSpeed(); yield return null; }
            float t0 = Time.unscaledTime;
            yield return WaitReal(8.5f);
            yield return EndRt();
            try { File.WriteAllText(Path.Combine(outDir, "tape_sea_marks.csv"), "at0x," + (Time.unscaledTime - t0).ToString("0.00", CultureInfo.InvariantCulture) + "\n", new UTF8Encoding(false)); } catch { }
            Check("r1237 tape sea finished", R5TimeControl.SpeedIndex == 0);
        }

        private static double ParseNum(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return 0;
            string pat = "\"" + key + "\":";
            int i = json.IndexOf(pat, StringComparison.Ordinal);
            if (i < 0) return 0;
            i += pat.Length;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            int j = i;
            while (j < json.Length && (char.IsDigit(json[j]) || json[j] == '-' || json[j] == '.')) j++;
            double v;
            double.TryParse(json.Substring(i, j - i), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
            return v;
        }
    }
}
