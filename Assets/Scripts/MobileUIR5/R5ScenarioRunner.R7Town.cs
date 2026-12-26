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
using UnityEngine.UI;

namespace MobileUIR5
{
    // r7_town: round-only operator scenario; plans drive real R3 placement APIs.
    public partial class R5ScenarioRunner
    {
        private class T7Res { public bool ok; public string detail = ""; }

        private Dictionary<string, object> t7Plan;
        private readonly List<object> t7ActionLog = new List<object>();
        private readonly List<object> t7DayEnter = new List<object>();
        private readonly List<string> t7Archived = new List<string>();
        private readonly HashSet<int> t7ArchivedDays = new HashSet<int>();
        private readonly List<string> t7Shots = new List<string>();
        private float t7T0;
        private bool t7CamDirty;
        private int t7MapViewDay = -1;
        private Vector2 t7PanMin = new Vector2(-1000f, -1000f);
        private Vector2 t7PanMax = new Vector2(1000f, 1000f);
        private bool t7PanLoaded;

        private static string T7Inv(double v)
        {
            return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        private void T7LoadPanLimits(CameraController cc)
        {
            if (t7PanLoaded || cc == null) return;
            t7PanLoaded = true;
            FieldInfo fmin = typeof(CameraController).GetField("panLimitMin", F9Inst);
            FieldInfo fmax = typeof(CameraController).GetField("panLimitMax", F9Inst);
            if (fmin != null && fmax != null)
            {
                t7PanMin = (Vector2)fmin.GetValue(cc);
                t7PanMax = (Vector2)fmax.GetValue(cc);
            }
            Debug.Log("[R7Town] pan limits " + t7PanMin + " .. " + t7PanMax);
        }

        private Vector3 T7GridToWorld(float gx, float gy)
        {
            GridSystem g = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
            if (g == null) return Vector3.zero;
            Vector3 p0 = g.GetWorldPosition(0, 0);
            Vector3 ax = g.GetWorldPosition(1, 0) - p0;
            Vector3 ay = g.GetWorldPosition(0, 1) - p0;
            return p0 + ax * gx + ay * gy;
        }

        private void T7ApplyCamera(float gx, float gy, float ortho)
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            T7LoadPanLimits(cam.GetComponent<CameraController>());
            Vector3 w = T7GridToWorld(gx, gy);
            Vector3 p = cam.transform.position;
            p.x = Mathf.Clamp(w.x, t7PanMin.x, t7PanMax.x);
            p.y = Mathf.Clamp(w.y, t7PanMin.y, t7PanMax.y);
            cam.transform.position = p;
            cam.orthographicSize = Mathf.Clamp(ortho, 1f, 20f);
        }

        private void T7EnsureMapView()
        {
            GridSystem g = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
            float w = g != null ? g.width : 100f;
            float h = g != null ? g.height : 130f;
            T7ApplyCamera(w * 0.5f, h * 0.5f, 12f);
        }

        private Vector2 T7CellScreen(int x, int y)
        {
            Vector3 s = cam.WorldToScreenPoint(T7GridToWorld(x + 0.5f, y + 0.5f));
            return new Vector2(s.x, s.y);
        }

        private static int T7PrivateInt(object o, Type t, string field)
        {
            FieldInfo f = t.GetField(field, F9Inst);
            return f != null ? Convert.ToInt32(f.GetValue(o)) : 0;
        }

        private bool T7PlaceOne(string bid, int x, int y, int rot, int variant, out string detail)
        {
            detail = "";
            GameManager gm = GameManager.Instance;
            BuildManager bm = BuildManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (gm == null || bm == null || rt == null || rt.engine == null) { detail = "no runtime"; return false; }
            BuildingData data = R5Data.DataFor(bid, false);
            if (data == null) { detail = "unknown data " + bid; return false; }
            if (gm.CurrentState == GameState.Building) bm.ExternalCancelBuild();
            if (gm.CurrentState != GameState.Normal) { detail = "state=" + gm.CurrentState; return false; }
            T7EnsureMapView();
            gm.RequestEnterBuildMode(data);
            if (gm.CurrentState != GameState.Building) { detail = "enter build failed state=" + gm.CurrentState; return false; }
            Vector2 sp = T7CellScreen(x, y);
            if (sp.x < 2f || sp.y < 2f || sp.x > Screen.width - 2f || sp.y > Screen.height - 2f)
            {
                bm.ExternalCancelBuild();
                detail = "cell offscreen px=" + T7Inv(sp.x) + "," + T7Inv(sp.y);
                return false;
            }
            bm.ExternalSetPreviewAt(sp);
            // Preview is centered on the click cell; shift the click by the measured offset once.
            if (bm.HasPreview && (bm.PreviewCell.x != x || bm.PreviewCell.y != y))
            {
                Vector2Int off = bm.PreviewCell - new Vector2Int(x, y);
                Vector2 sp2 = T7CellScreen(x - off.x, y - off.y);
                if (sp2.x >= 2f && sp2.y >= 2f && sp2.x <= Screen.width - 2f && sp2.y <= Screen.height - 2f)
                {
                    sp = sp2;
                    bm.ExternalSetPreviewAt(sp);
                }
            }
            if (!bm.HasPreview || bm.PreviewCell.x != x || bm.PreviewCell.y != y)
            {
                Vector2Int pc = bm.PreviewCell;
                bm.ExternalCancelBuild();
                detail = "preview cell " + pc.x + "," + pc.y + " want " + x + "," + y;
                return false;
            }
            R56Storefront tmpl = R56Storefront.Of(data.prefab);
            int vc = tmpl != null ? tmpl.VariantCount : 1;
            if (vc > 1 && variant > 0)
            {
                int curV = T7PrivateInt(bm, typeof(BuildManager), "previewVariant");
                int delta = ((variant - curV) % vc + vc) % vc;
                for (int i = 0; i < delta; i++) bm.ExternalVariantPreview();
            }
            int curRot = T7PrivateInt(bm, typeof(BuildManager), "previewOrientation") & 1;
            if ((rot & 1) != curRot) bm.ExternalRotatePreview();
            bm.ExternalSetPreviewAt(sp);
            int gotRot = T7PrivateInt(bm, typeof(BuildManager), "previewOrientation") & 1;
            int gotVar = vc > 1 ? (T7PrivateInt(bm, typeof(BuildManager), "previewVariant") % vc) : 0;
            Vector2Int pc2 = bm.PreviewCell;
            if (pc2.x != x || pc2.y != y || gotRot != (rot & 1) || (vc > 1 && variant < vc && gotVar != variant))
            {
                bm.ExternalCancelBuild();
                detail = "preview cell=" + pc2.x + "," + pc2.y + " rot=" + gotRot + " var=" + gotVar;
                return false;
            }
            if (!bm.PreviewCanBuild)
            {
                detail = "deny: " + bm.PreviewDenyReason;
                bm.NoteR3Denied();
                bm.ExternalCancelBuild();
                return false;
            }
            bool ok = bm.ExternalConfirmPlacement(false);
            if (gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
            if (!ok) { detail = "confirm failed"; return false; }
            ER3Building eb = rt.engine.buildings.Count > 0 ? rt.engine.buildings[rt.engine.buildings.Count - 1] : null;
            string baseBid;
            string expectBid = R6SkinCatalog.TryBaseId(bid, out baseBid) ? baseBid : bid;
            if (eb == null || eb.bid != expectBid || eb.x != x || eb.y != y)
            {
                detail = "engine mismatch last=" + (eb != null ? eb.bid + "@" + eb.x + "," + eb.y : "null");
                return false;
            }
            detail = "uid=" + eb.uid + " rot=" + eb.rot + " paid=" + T7Inv(eb.paid);
            return true;
        }

        private bool T7Road(List<Vector2Int> cells, out string detail)
        {
            detail = "";
            GameManager gm = GameManager.Instance;
            BuildManager bm = BuildManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (gm == null || bm == null || rt == null || rt.engine == null) { detail = "no runtime"; return false; }
            BuildingData data = R5Data.DataFor("road", false);
            if (data == null) { detail = "no road data"; return false; }
            if (gm.CurrentState == GameState.Building) bm.ExternalCancelBuild();
            if (gm.CurrentState != GameState.Normal) { detail = "state=" + gm.CurrentState; return false; }
            int before = 0;
            foreach (ER3Building b in rt.engine.buildings) if (b.is_road) before++;
            gm.RequestEnterBuildMode(data);
            if (gm.CurrentState != GameState.Building) { detail = "enter build failed"; return false; }
            string deny; int failed;
            int placed = bm.ExternalCommitRoadPath(cells, out deny, out failed);
            bm.ExternalCancelBuild();
            if (gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
            int after = 0;
            foreach (ER3Building b in rt.engine.buildings) if (b.is_road) after++;
            detail = "placed=" + placed + "/" + cells.Count + " roads=" + before + "->" + after;
            if (failed >= 0) detail += " fail@" + failed + " " + deny;
            return placed == cells.Count && after - before == cells.Count;
        }

        private bool T7Demolish(string bid, int x, int y, out string detail)
        {
            detail = "";
            GameManager gm = GameManager.Instance;
            BuildManager bm = BuildManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (gm == null || bm == null || rt == null || rt.engine == null) { detail = "no runtime"; return false; }
            if (gm.CurrentState == GameState.Building) bm.ExternalCancelBuild();
            if (gm.CurrentState != GameState.Normal) { detail = "state=" + gm.CurrentState; return false; }
            ER3Building eb = null;
            foreach (ER3Building b in rt.engine.buildings)
                if (b.bid == bid && b.x == x && b.y == y) { eb = b; break; }
            if (eb == null) { detail = "not found"; return false; }
            if (eb.is_gift) { detail = "gift"; return false; }
            int uid = eb.uid;
            BuildingInstance inst = rt.InstanceForUid(uid);
            if (inst == null) { detail = "no instance uid=" + uid; return false; }
            bool ok = bm.ExternalDemolishBuilding(inst);
            bool gone = ok && !rt.engine.by_uid.ContainsKey(uid);
            detail = ok ? ("uid=" + uid + (gone ? "" : " still-in-engine")) : "demolish rejected";
            return gone;
        }

        private bool T7Crop(int x, int y, string crop, out string detail)
        {
            detail = "";
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt == null || rt.engine == null) { detail = "no runtime"; return false; }
            ER3Building eb = null;
            foreach (ER3Building b in rt.engine.buildings)
                if (b.bid == "farm" && b.x == x && b.y == y) { eb = b; break; }
            if (eb == null) { detail = "farm not found"; return false; }
            int uid = eb.uid;
            bool ok = rt.SetCrop(uid, crop);
            detail = "uid=" + uid + " crop=" + (ok ? crop : "unchanged");
            return ok;
        }

        private IEnumerator T7MoveOp(string bid, int fx, int fy, int tx, int ty, T7Res res)
        {
            GameManager gm = GameManager.Instance;
            BuildManager bm = BuildManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (gm == null || bm == null || rt == null || rt.engine == null || cam == null) { res.detail = "no runtime"; yield break; }
            if (gm.CurrentState == GameState.Building) bm.ExternalCancelBuild();
            if (gm.CurrentState != GameState.Normal) { res.detail = "state=" + gm.CurrentState; yield break; }
            ER3Building eb = null;
            foreach (ER3Building b in rt.engine.buildings)
                if (b.bid == bid && b.x == fx && b.y == fy) { eb = b; break; }
            if (eb == null) { res.detail = "not found"; yield break; }
            if (eb.is_gift) { res.detail = "gift"; yield break; }
            if (eb.is_road) { res.detail = "road-move-unsupported"; yield break; }
            int uid = eb.uid;
            BuildingInstance inst = rt.InstanceForUid(uid);
            if (inst == null) { res.detail = "no instance"; yield break; }
            bm.EnterMoveMode();
            if (!bm.IsInMoveMode) { res.detail = "enter move failed"; yield break; }
            Vector3 wf = T7GridToWorld(fx + 0.5f, fy + 0.5f);
            Vector3 wt = T7GridToWorld(tx + 0.5f, ty + 0.5f);
            Vector3 mid = (wf + wt) * 0.5f;
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.777f;
            float span = Mathf.Max(Mathf.Abs(wt.y - wf.y) * 0.5f + 1.5f, (Mathf.Abs(wt.x - wf.x) * 0.5f + 1.5f) / Mathf.Max(0.5f, aspect));
            float ortho = Mathf.Clamp(span * 1.15f, 2f, 20f);
            T7LoadPanLimits(cam.GetComponent<CameraController>());
            Vector3 p = cam.transform.position;
            p.x = Mathf.Clamp(mid.x, t7PanMin.x, t7PanMax.x);
            p.y = Mathf.Clamp(mid.y, t7PanMin.y, t7PanMax.y);
            cam.transform.position = p;
            cam.orthographicSize = ortho;
            yield return null;
            yield return null;
            Vector3 s3f = cam.WorldToScreenPoint(wf);
            Vector3 s3t = cam.WorldToScreenPoint(wt);
            Vector2 sf = new Vector2(s3f.x, s3f.y);
            Vector2 st = new Vector2(s3t.x, s3t.y);
            if (s3f.z <= 0f || s3t.z <= 0f
                || sf.x < 2f || sf.y < 2f || sf.x > Screen.width - 2f || sf.y > Screen.height - 2f
                || st.x < 2f || st.y < 2f || st.x > Screen.width - 2f || st.y > Screen.height - 2f)
            {
                bm.ExitMoveMode();
                res.detail = "move cells offscreen";
                yield break;
            }
            bool began = bm.ExternalBeginCarry(inst, sf);
            if (!began) { bm.ExitMoveMode(); res.detail = "begin carry failed"; yield break; }
            yield return null;
            bm.ExternalUpdateCarry(st);
            Vector2Int got = bm.CarriedTarget;
            if (got.x != tx || got.y != ty)
            {
                Vector2Int off = got - new Vector2Int(tx, ty);
                st = cam.WorldToScreenPoint(T7GridToWorld(tx - off.x + 0.5f, ty - off.y + 0.5f));
                bm.ExternalUpdateCarry(st);
                got = bm.CarriedTarget;
            }
            bool can = bm.PreviewCanBuild;
            string why = bm.PreviewDenyReason;
            if (got.x != tx || got.y != ty || !can)
            {
                if (!can) bm.NoteR3Denied();
                bm.ExternalCancelCarry();
                res.detail = "target=" + got.x + "," + got.y + " can=" + can + " reason=" + why;
                yield break;
            }
            bool ok = bm.ExternalCommitCarry();
            yield return null;
            ER3Building after = null;
            bool moved = rt.engine.by_uid.TryGetValue(uid, out after) && after.x == tx && after.y == ty;
            if (!ok || !moved)
            {
                if (bm.IsCarrying) bm.ExternalCancelCarry();
                else bm.ExitMoveMode();
                res.detail = ok ? "engine not moved" : "commit carry failed";
                yield break;
            }
            res.ok = true;
            res.detail = "uid=" + uid + " " + fx + "," + fy + "->" + tx + "," + ty;
            t7CamDirty = true;
        }

        private IEnumerator T7DoAction(int day, Dictionary<string, object> a)
        {
            string op = J.Str(a, "op", "");
            var row = new Dictionary<string, object>
            {
                ["day"] = day, ["op"] = op,
                ["day_remaining"] = Math.Round(GameManager.Instance != null ? GameManager.Instance.DayTimeRemaining : 0f, 2),
            };
            bool ok = false;
            string detail = "";
            if (op == "place")
            {
                string bid = J.Str(a, "bid", "");
                int x = J.Int(a, "x"), y = J.Int(a, "y"), rot = J.Int(a, "rot"), variant = J.Int(a, "variant");
                row["bid"] = bid; row["x"] = x; row["y"] = y; row["rot"] = rot; row["variant"] = variant;
                ok = T7PlaceOne(bid, x, y, rot, variant, out detail);
            }
            else if (op == "road")
            {
                var cells = new List<Vector2Int>();
                List<object> arr = J.Arr(a, "cells");
                if (arr != null)
                    foreach (object c in arr)
                    {
                        List<object> p = J.Arr(c);
                        if (p != null && p.Count >= 2) cells.Add(new Vector2Int((int)J.Num(p[0]), (int)J.Num(p[1])));
                    }
                row["cells"] = cells.Count;
                ok = T7Road(cells, out detail);
            }
            else if (op == "move")
            {
                string bid = J.Str(a, "bid", "");
                List<object> from = J.Arr(a, "from");
                List<object> to = J.Arr(a, "to");
                int fx = from != null ? (int)J.Num(from[0]) : 0, fy = from != null ? (int)J.Num(from[1]) : 0;
                int tx = to != null ? (int)J.Num(to[0]) : 0, ty = to != null ? (int)J.Num(to[1]) : 0;
                row["bid"] = bid; row["from"] = fx + "," + fy; row["to"] = tx + "," + ty;
                var res = new T7Res();
                yield return T7MoveOp(bid, fx, fy, tx, ty, res);
                ok = res.ok; detail = res.detail;
            }
            else if (op == "demolish")
            {
                string bid = J.Str(a, "bid", "");
                int x = J.Int(a, "x"), y = J.Int(a, "y");
                row["bid"] = bid; row["x"] = x; row["y"] = y;
                ok = T7Demolish(bid, x, y, out detail);
            }
            else if (op == "crop")
            {
                int x = J.Int(a, "x"), y = J.Int(a, "y");
                string crop = J.Str(a, "crop", "");
                row["x"] = x; row["y"] = y; row["crop"] = crop;
                ok = T7Crop(x, y, crop, out detail);
            }
            else detail = "unknown op";
            row["ok"] = ok;
            row["detail"] = detail ?? "";
            t7ActionLog.Add(row);
            string label = row.ContainsKey("bid") ? Convert.ToString(row["bid"]) : (row.ContainsKey("crop") ? crop_label(row) : "");
            Debug.Log("[R7Town] day=" + day + " " + op + " " + (ok ? "OK " : "FAIL ") + label + " " + detail);
            if (op == "place" || op == "road" || op == "move" || op == "demolish" || op == "crop")
            {
                string at = row.ContainsKey("x") ? (row["x"] + "," + row["y"]) : (row.ContainsKey("to") ? Convert.ToString(row["to"]) : "");
                Check("t7 d" + day + " " + op + " " + label + " @" + at + " rem" + row["day_remaining"], ok, detail);
            }
        }

        private static string crop_label(Dictionary<string, object> row)
        {
            return Convert.ToString(row["crop"]);
        }

        private IEnumerator T7RunActions(int day)
        {
            List<object> days = J.Arr(t7Plan, "days");
            if (days == null) yield break;
            Dictionary<string, object> dd = null;
            foreach (object o in days)
            {
                Dictionary<string, object> d = J.Obj(o);
                if (d != null && J.Int(d, "day") == day) { dd = d; break; }
            }
            if (dd == null) yield break;
            List<object> acts = J.Arr(dd, "actions");
            if (acts == null || acts.Count == 0) yield break;
            if (t7MapViewDay != day)
            {
                T7EnsureMapView();
                yield return null;
                yield return null;
                t7MapViewDay = day;
                t7CamDirty = false;
            }
            for (int i = 0; i < acts.Count; i++)
            {
                Dictionary<string, object> a = J.Obj(acts[i]);
                if (a == null) continue;
                while (true)
                {
                    GameManager gm = GameManager.Instance;
                    if (gm == null || gm.day != day || gm.CurrentState == GameState.Transitioning || gm.CurrentState == GameState.Finale) yield break;
                    if (gm.CurrentState == GameState.Building) { BuildManager.Instance.ExternalCancelBuild(); yield return null; continue; }
                    if (gm.CurrentState != GameState.Normal) { yield return null; continue; }
                    if (ui != null && ui.dayIntro.Visible)
                    {
                        if (ui.dayIntro.Elapsed > 0.28f) ui.dayIntro.Skip();
                        yield return null;
                        continue;
                    }
                    float atRem = (float)J.Num(a, "at_remaining", 999);
                    if (gm.DayTimeRemaining > atRem + 0.05f) { yield return null; continue; }
                    break;
                }
                if (t7CamDirty)
                {
                    T7EnsureMapView();
                    yield return null;
                    yield return null;
                    t7CamDirty = false;
                }
                yield return T7DoAction(day, a);
            }
            if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Building) BuildManager.Instance.ExternalCancelBuild();
        }

        private IEnumerator T7SkipIntro()
        {
            float t = 0f;
            while (t < 8f)
            {
                if (ui != null && ui.Active && ui.dayIntro.Visible)
                {
                    if (ui.dayIntro.Elapsed > 0.3f) ui.dayIntro.Skip();
                    t += Time.unscaledDeltaTime;
                    yield return null;
                    continue;
                }
                if (ui != null && ui.Active && ui.HudVisible) break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator T7ContinueFromMenu()
        {
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 30f);
            yield return WaitReal(1.2f);
            object mc = F9FindComp("WaterlineMenuController");
            bool has = F9BoolProp(mc, "HasSaveState");
            bool cont = F9BoolProp(mc, "ContinueVisible");
            int sday = F9IntProp(mc, "SavedDay");
            Check("t7 menu continue visible", mc != null && has && cont, "has=" + has + " cont=" + cont + " day=" + sday);
            if (mc == null || !has || !cont) yield break;
            // hold the day timer during load so late-day saves do not roll over
            Time.timeScale = 0f;
            F9Call(mc, "ClickButton", 0);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null
                && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                && GameManager.Instance.CurrentState == GameState.Normal, 30f);
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 40 && ui != null && ui.dayIntro.Visible; i++)
            {
                ui.dayIntro.Skip();
                yield return null;
                yield return null;
            }
        }

        private IEnumerator T7ManagementMode()
        {
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            List<object> shots = J.Arr(t7Plan, "shots");
            Dictionary<string, object> stop = J.Obj(t7Plan, "stop");
            string stopType = J.Str(stop, "type", "day_start");
            int stopDay = J.Int(stop, "day", 9);
            float saveRemaining = (float)J.Num(stop, "save_remaining", 15);
            var shotDone = new HashSet<int>();
            var actionsDone = new HashSet<int>();
            var archiveDays = new HashSet<int>();
            List<object> archList = J.Arr(stop, "archive_days");
            if (archList != null) foreach (object ao in archList) archiveDays.Add((int)J.Num(ao));
            for (int g = 0; g < 8 && ui != null && ui.Active && ui.SpeedIndex != 2 && !ui.PausedNow; g++)
            {
                ui.CycleSpeed();
                yield return null;
            }
            float uiWait0 = Time.unscaledTime;
            while ((ui == null || !ui.Active) && gm != null && gm.day < 10 && gm.CurrentState != GameState.Finale && Time.unscaledTime - uiWait0 < 20f) yield return null;
            Time.timeScale = 1f;
            if (gm != null && (gm.day >= 10 || gm.CurrentState == GameState.Finale))
            {
                T7WriteReport("management");
                Debug.Log("[R7Town] stopped before UI active day=" + gm.day + " state=" + gm.CurrentState);
                yield break;
            }
            bool wrote = false;
            float deadline = Time.unscaledTime + 4200f;
            while (Time.unscaledTime < deadline)
            {
                yield return null;
                if (gm == null || rt == null || rt.engine == null) break;
                if (gm.day >= 10 || gm.CurrentState == GameState.Finale) break;
                if (ui != null && ui.dayIntro.Visible)
                {
                    if (ui.dayIntro.Elapsed > 0.28f) ui.dayIntro.Skip();
                    continue;
                }
                if (gm.CurrentState != GameState.Normal || ui == null || !ui.Active) continue;
                if (ui.SpeedIndex != 2 && !ui.PausedNow) { ui.CycleSpeed(); continue; }
                if (Time.timeScale <= 0f) continue;
                int day = gm.day;
                if (!actionsDone.Contains(day))
                {
                    actionsDone.Add(day);
                    if (archiveDays.Contains(day) && t7ArchivedDays.Add(day))
                    {
                        gm.SaveGameState();
                        string src = SaveManager.GetSaveFilePath();
                        string dst = Path.Combine(outDir, "save_day" + day + ".json");
                        if (File.Exists(src)) { File.Copy(src, dst, true); t7Archived.Add(dst); }
                    }
                    t7DayEnter.Add(new Dictionary<string, object>
                    {
                        ["day"] = day, ["t"] = rt.engine.t, ["funds"] = Math.Round(rt.engine.funds, 2),
                        ["stock"] = Math.Round(rt.engine.stock, 2), ["pop"] = rt.engine.TotalPop(),
                        ["buildings"] = rt.engine.buildings.Count, ["day_timer"] = Math.Round(gm.DayTimeRemaining, 2),
                    });
                    yield return T7RunActions(day);
                    continue;
                }
                if (stopType == "day_start" && day >= stopDay)
                {
                    yield return WaitReal(0.3f);
                    T7WriteReport("management");
                    wrote = true;
                    Debug.Log("[R7Town] stop day_start day=" + day + " t=" + rt.engine.t + " funds=" + T7Inv(rt.engine.funds));
                    yield break;
                }
                if (stopType == "day_end" && day == stopDay && gm.DayTimeRemaining <= saveRemaining)
                {
                    T7WriteReport("management");
                    wrote = true;
                    double rem = gm.DayTimeRemaining;
                    gm.SaveGameState();
                    Debug.Log("[R7Town] stop day_end save day=" + day + " remaining=" + T7Inv(rem) + " t=" + rt.engine.t);
                    yield break;
                }
                if (stopType == "day_end_battle" && day == stopDay && gm.DayTimeRemaining <= saveRemaining)
                {
                    T7WriteReport("management");
                    wrote = true;
                    double rem = gm.DayTimeRemaining;
                    gm.SaveGameState();
                    Debug.Log("[R7Town] day_end_battle save day=" + day + " remaining=" + T7Inv(rem) + " t=" + rt.engine.t);
                    yield return T7BattleMode();
                    yield break;
                }
                bool didShot = false;
                if (shots != null)
                {
                    for (int i = 0; i < shots.Count; i++)
                    {
                        if (shotDone.Contains(i)) continue;
                        Dictionary<string, object> s = J.Obj(shots[i]);
                        if (s == null || J.Int(s, "day") != day) continue;
                        float atRem = (float)J.Num(s, "at_remaining", 999);
                        if (gm.DayTimeRemaining > atRem + 0.05f) continue;
                        shotDone.Add(i);
                        yield return T7TakeShot(s);
                        didShot = true;
                        break;
                    }
                }
                if (didShot) continue;
            }
            if (!wrote) T7WriteReport("management_timeout");
        }

        private IEnumerator T7TakeShot(Dictionary<string, object> s)
        {
            string file = J.Str(s, "file", "shot.png");
            float cx = (float)J.Num(s, "cx", 50);
            float cy = (float)J.Num(s, "cy", 65);
            float ortho = (float)J.Num(s, "ortho", 6);
            // dismiss Kira's story bubble like a player tapping/space so shots stay clean
            KiraController kc = KiraController.Instance;
            if (kc != null)
            {
                FieldInfo skipField = typeof(KiraController).GetField("skipBubble", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int i = 0; i < 4 && kc.SpeechBubbleVisible; i++)
                {
                    if (skipField != null) skipField.SetValue(kc, true);
                    yield return new WaitForSecondsRealtime(0.25f);
                }
            }
            float light = (float)J.Num(s, "light", -1);
            if (light >= 0f) R61SetLighting(Mathf.Clamp01(light));
            T7ApplyCamera(cx, cy, ortho);
            yield return null;
            yield return null;
            if (light >= 0f) { yield return null; yield return WaitReal(0.3f); }
            yield return ShotWin(file);
            t7Shots.Add(file);
            if (light >= 0f) R61SetLighting(-1f);
        }

        private List<object> T7BuildingRows()
        {
            var list = new List<object>();
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt == null || rt.engine == null) return list;
            foreach (ER3Building b in rt.engine.buildings)
            {
                Dictionary<string, object> ex = rt.engine.ExplainBuilding(b.uid);
                if (ex == null) continue;
                ex["rot"] = b.rot;
                ex["is_road"] = b.is_road;
                ex["crop"] = b.crop;
                ex["accessible"] = b.accessible;
                ex["finish_at"] = b.finish_at;
                ex["day_income"] = Math.Round(b.day_income, 3);
                ex["income_total"] = Math.Round(b.income_total, 3);
                ex["shortage_active"] = b.shortage_active;
                ex["stocked_out"] = b.stocked_out;
                list.Add(ex);
            }
            return list;
        }

        private Dictionary<string, object> T7BaseReport(string tag)
        {
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            var rep = new Dictionary<string, object>
            {
                ["scenario"] = "r7_town",
                ["mode"] = t7Plan != null ? J.Str(t7Plan, "mode", "new") : "",
                ["town"] = t7Plan != null ? J.Str(t7Plan, "town", "") : "",
                ["tag"] = tag,
                ["elapsed_s"] = Math.Round(Time.unscaledTime - t7T0, 1),
                ["save_file"] = SaveManager.GetSaveFilePath(),
                ["action_log"] = t7ActionLog,
                ["day_enter"] = t7DayEnter,
                ["archived_saves"] = new List<string>(t7Archived),
                ["shots"] = new List<string>(t7Shots),
                ["checks"] = new List<string>(checks),
            };
            if (gm != null)
            {
                rep["day"] = gm.day;
                rep["day_timer"] = Math.Round(gm.DayTimeRemaining, 2);
                rep["state"] = gm.CurrentState.ToString();
            }
            if (rt != null && rt.engine != null)
            {
                ER3Engine e = rt.engine;
                rep["engine"] = new Dictionary<string, object>
                {
                    ["day"] = e.day, ["t"] = e.t, ["funds"] = Math.Round(e.funds, 2), ["stock"] = Math.Round(e.stock, 2),
                    ["pop"] = e.TotalPop(), ["cap"] = Math.Round(e.cap, 2), ["buildings"] = e.buildings.Count,
                    ["actions"] = e.actions, ["failed_actions"] = e.failed_actions,
                    ["last_status"] = e.last_status ?? "", ["acted_at"] = e.acted_at,
                    ["saving_ticks"] = e.saving_ticks, ["observing_ticks"] = e.observing_ticks,
                    ["idle_ticks"] = e.idle_ticks, ["cooldown_ticks"] = e.cooldown_ticks,
                    ["wait_broke"] = e.wait_broke, ["wait_can_buy"] = e.wait_can_buy,
                    ["shortage_events"] = e.shortage_events, ["stockout_events"] = e.stockout_events,
                    ["restock_events"] = e.restock_events, ["waste_events"] = e.waste_events,
                };
                rep["daily"] = e.daily;
                rep["day_stats"] = e.day_stats;
                rep["flow"] = e.flow;
                rep["buildings"] = T7BuildingRows();
                var cats = new Dictionary<string, int>();
                var counts = new Dictionary<string, int>();
                int roads = 0;
                foreach (ER3Building b in e.buildings)
                {
                    string c = b.d != null ? b.d.cat : "?";
                    cats.TryGetValue(c, out int cv);
                    cats[c] = cv + 1;
                    if (b.is_road) roads++;
                    counts.TryGetValue(b.bid, out int bv);
                    counts[b.bid] = bv + 1;
                }
                cats["road_tiles"] = roads;
                rep["counts_category"] = cats;
                rep["counts_bid"] = counts;
                rep["softlock"] = e.DiagnoseSoftlock();
            }
            return rep;
        }

        private void T7WriteReportDict(string tag, Dictionary<string, object> rep)
        {
            string path = Path.Combine(outDir, "town_report_" + tag + ".json");
            try
            {
                File.WriteAllText(path, ER3Json.Write(rep, true), new UTF8Encoding(false));
                Debug.Log("[R7Town] report " + path);
            }
            catch (Exception ex)
            {
                Debug.LogError("[R7Town] report write failed: " + ex);
            }
        }

        private void T7WriteReport(string tag)
        {
            T7WriteReportDict(tag, T7BaseReport(tag));
        }

        private IEnumerator T7BattleMode()
        {
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (gm == null || rt == null || rt.engine == null) { Check("t7 battle runtime", false); yield break; }
            for (int g = 0; g < 6 && ui != null && ui.Active && ui.SpeedIndex != 0 && !ui.PausedNow; g++)
            {
                ui.CycleSpeed();
                yield return null;
            }
            t7DayEnter.Add(new Dictionary<string, object>
            {
                ["day"] = gm.day, ["t"] = rt.engine.t, ["funds"] = Math.Round(rt.engine.funds, 2),
                ["stock"] = Math.Round(rt.engine.stock, 2), ["pop"] = rt.engine.TotalPop(),
                ["buildings"] = rt.engine.buildings.Count, ["day_timer"] = Math.Round(gm.DayTimeRemaining, 2),
                ["mode"] = "battle_continue",
            });
            yield return WaitReal(0.5f);
            float deadline = Time.unscaledTime + 1300f;
            while (Time.unscaledTime < deadline)
            {
                yield return null;
                if (gm.day >= 10 || gm.CurrentState == GameState.Finale) break;
                if (ui != null && ui.Active && ui.dayIntro.Visible && ui.dayIntro.Elapsed > 0.28f) ui.dayIntro.Skip();
            }
            float finaleAt = Time.unscaledTime;
            R7BattleController c = null;
            float w0 = Time.unscaledTime;
            while (Time.unscaledTime - w0 < 45f && (c = R7BattleController.Instance) == null) yield return null;
            Check("t7 battle controller started", c != null, "state=" + gm.CurrentState);
            if (c == null) { T7WriteReport("battle_nocontroller"); yield break; }
            bool shotA = false, shotB = false;
            int maxViews = 0, maxFx = 0;
            while (Time.unscaledTime < deadline && !c.finished)
            {
                yield return null;
                if (c.world != null)
                {
                    maxViews = Math.Max(maxViews, c.world.ActiveResidentViews);
                    maxFx = Math.Max(maxFx, c.world.ActiveFxCount);
                }
                double now = c.sim != null ? c.sim.now : 0;
                if (!shotA && now >= 8.0) { shotA = true; yield return R7Shot(c, "battle_01_start.png"); }
                if (!shotB && now >= 45.0) { shotB = true; yield return R7Shot(c, "battle_02_mid.png"); }
            }
            Check("t7 battle finished", c.finished && c.summary != null, "finished=" + c.finished + " real=" + Math.Round(Time.unscaledTime - finaleAt, 1));
            if (!c.finished) { T7WriteReport("battle_timeout"); yield break; }
            var ev = new R7EndingView();
            yield return R7WaitEnding(c, ev);
            string outcome = c.summary != null ? c.summary.outcome : c.sim.outcome;
            string ending = c.summary != null ? c.summary.ending : "none";
            Check("t7 battle ending presented", !string.IsNullOrEmpty(ev.title), "title=" + ev.title + " outcome=" + outcome + " ending=" + ending);
            yield return WaitReal(1.0f);
            yield return R7Shot(c, "battle_03_ending.png");
            Dictionary<string, object> sum = null;
            bool sumFromSnap = false;
            if (rt.day10Snapshot != null)
            {
                object so;
                if (rt.day10Snapshot.TryGetValue("summary", out so)) { sum = so as Dictionary<string, object>; sumFromSnap = sum != null; }
            }
            if (sum == null) sum = rt.engine.summary_data;
            Dictionary<string, object> rep = T7BaseReport("battle");
            rep["battle"] = R7BattleReportSummary(c, maxViews, maxFx);
            rep["ending"] = new Dictionary<string, object>
            {
                ["title"] = ev.title, ["body"] = ev.body, ["stats_left"] = ev.stats, ["stats_right"] = ev.stats2,
                ["neutral"] = ev.neutral, ["outcome"] = outcome, ["ending"] = ending,
            };
            rep["summary"] = sum;
            rep["summary_from_snapshot"] = sumFromSnap;
            rep["daily"] = rt.engine.daily;
            rep["final"] = new Dictionary<string, object>
            {
                ["day"] = gm.day, ["state"] = gm.CurrentState.ToString(), ["engine_day"] = rt.engine.day,
                ["t"] = rt.engine.t, ["buildings"] = rt.engine.buildings.Count, ["pop"] = rt.engine.TotalPop(),
            };
            T7WriteReportDict("battle", rep);
            yield return WaitReal(3.0f);
            Button retBtn = ev.retBtn;
            bool clicked = retBtn != null && F9ClickButton(retBtn, "t7-ending-return");
            if (!clicked && retBtn != null) { retBtn.onClick.Invoke(); clicked = true; }
            Debug.Log("[R7Town] battle ending return clicked=" + clicked + " outcome=" + outcome + " ending=" + ending);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline", 20f);
            yield return WaitReal(1.5f);
        }

        private IEnumerator RunR7Town()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            t7T0 = Time.unscaledTime;
            t7Plan = null;
            t7ActionLog.Clear();
            t7DayEnter.Clear();
            t7Shots.Clear();
            t7MapViewDay = -1;
            t7CamDirty = false;
            t7PanLoaded = false;
            string planPath = ArgOf(Environment.GetCommandLineArgs(), "-r7plan");
            if (string.IsNullOrEmpty(planPath) || !File.Exists(planPath))
            {
                Check("t7 plan exists", false, planPath ?? "null");
                yield break;
            }
            try { t7Plan = J.Obj(ER3Json.Parse(File.ReadAllText(planPath))); }
            catch (Exception ex) { Check("t7 plan parse", false, ex.Message); yield break; }
            if (t7Plan == null) { Check("t7 plan object", false); yield break; }
            string mode = J.Str(t7Plan, "mode", "new");
            Check("t7 plan loaded", true, "mode=" + mode + " town=" + J.Str(t7Plan, "town", "") + " plan=" + planPath);
            if (mode == "new") yield return DriveEntryFlow(false);
            else yield return T7ContinueFromMenu();
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (gm == null || rt == null || rt.engine == null) { Check("t7 runtime ready", false); yield break; }
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            T7LoadPanLimits(cam != null ? cam.GetComponent<CameraController>() : null);
            Check("t7 runtime ready", gm != null && rt.engine != null, "day=" + gm.day + " t=" + rt.engine.t + " funds=" + T7Inv(rt.engine.funds) + " b=" + rt.engine.buildings.Count + " state=" + gm.CurrentState);
            if (mode == "battle" || gm.day >= 10 || gm.CurrentState == GameState.Finale)
            {
                Time.timeScale = 1f;
                yield return T7BattleMode();
                yield break;
            }
            yield return T7ManagementMode();
            if (gm != null && (gm.day >= 10 || gm.CurrentState == GameState.Finale))
            {
                Time.timeScale = 1f;
                yield return T7BattleMode();
            }
        }
    }
}
