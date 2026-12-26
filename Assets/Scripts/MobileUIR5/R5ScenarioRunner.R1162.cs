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
    // R11.6.2-B audit scenarios: 8 formal buildings through the real catalog/placement UI,
    // and a three-round management -> battle -> ending -> menu memory loop.
    public partial class R5ScenarioRunner
    {
        private static readonly string[] R1162Build8Ids =
        {
            "apartment", "orchard", "fishery", "ranch", "well", "clinic", "market", "clock_tower"
        };

        private IEnumerator R1162Tap(Vector2 screenPos, int pointerId = 91, float hold = 0.12f)
        {
            ui.touch.InjectDown(pointerId, screenPos);
            yield return null;
            yield return null;
            yield return WaitReal(hold);
            ui.touch.InjectUp(pointerId, screenPos);
            yield return WaitReal(0.45f);
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct R1162Pmc
        {
            public uint cb; public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize, WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage, PeakPagefileUsage;
        }

        [System.Runtime.InteropServices.DllImport("psapi.dll", SetLastError = true)]
        private static extern bool GetProcessMemoryInfo(IntPtr hProcess, out R1162Pmc counters, uint size);

        private static void R1162WinMem(out double wsMb, out double privMb)
        {
            wsMb = 0; privMb = 0;
            try
            {
                System.Diagnostics.Process proc = System.Diagnostics.Process.GetCurrentProcess();
                R1162Pmc c;
                c.cb = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(R1162Pmc));
                if (GetProcessMemoryInfo(proc.Handle, out c, c.cb))
                {
                    wsMb = c.WorkingSetSize.ToUInt64() / 1048576.0;
                    privMb = c.PagefileUsage.ToUInt64() / 1048576.0;
                }
            }
            catch (Exception) { }
        }

        private Dictionary<string, object> R1162Mem(object phase)
        {
            System.Diagnostics.Process proc = System.Diagnostics.Process.GetCurrentProcess();
            proc.Refresh();
            double wsMb, privMb;
            R1162WinMem(out wsMb, out privMb);
            Texture2D[] tex = Resources.FindObjectsOfTypeAll<Texture2D>();
            long texPx = 0;
            int texBig = 0;
            foreach (Texture2D t in tex)
            {
                if (t == null) continue;
                long px = (long)t.width * t.height;
                texPx += px;
                if (t.width >= 512 && t.height >= 512) texBig++;
            }
            Sprite[] sprites = Resources.FindObjectsOfTypeAll<Sprite>();
            Material[] mats = Resources.FindObjectsOfTypeAll<Material>();
            AudioClip[] clips = Resources.FindObjectsOfTypeAll<AudioClip>();
            GameObject[] gos = Resources.FindObjectsOfTypeAll<GameObject>();
            RenderTexture[] rts = Resources.FindObjectsOfTypeAll<RenderTexture>();
            long rtBytes = 0;
            foreach (RenderTexture r in rts) if (r != null) rtBytes += (long)r.width * r.height * 4L * Math.Max(1, r.volumeDepth);
            int activeGos = 0;
            foreach (GameObject g in gos) if (g != null && g.activeInHierarchy) activeGos++;
            R7BattleController bc = R7BattleController.Instance;
            R7BattleWorld bw = bc != null ? bc.world : null;
            int art01Tex = 0, art01Sprites = 0, art01Pending = 0;
            if (bw != null)
            {
                var ar = bw.Art01Report();
                if (ar != null) { art01Sprites = System.Convert.ToInt32(ar["loadedSprites"]); art01Tex = System.Convert.ToInt32(ar["loadedTextures"]); }
                art01Pending = bw.PrewarmPending;
            }
            return new Dictionary<string, object>
            {
                ["tex_mb_est"] = Math.Round(texPx * 4 / 1048576.0, 1),
                ["rt_count"] = rts.Length, ["rt_mb"] = Math.Round(rtBytes / 1048576.0, 1),
                ["scene_count"] = SceneManager.sceneCount,
                ["art01_tex"] = art01Tex, ["art01_sprites"] = art01Sprites, ["art01_pending"] = art01Pending,
                ["phase"] = phase,
                ["real_s"] = Math.Round(Time.realtimeSinceStartup, 2),
                ["frame"] = Time.frameCount,
                ["scene"] = SceneManager.GetActiveScene().name,
                ["gc_total_mb"] = Math.Round(GC.GetTotalMemory(false) / 1048576.0, 2),
                ["gc_heap_mb"] = Math.Round(GC.GetTotalMemory(true) / 1048576.0, 2),
                ["gc0"] = GC.CollectionCount(0), ["gc1"] = GC.CollectionCount(1), ["gc2"] = GC.CollectionCount(2),
                ["working_set_mb"] = Math.Round(wsMb, 1),
                ["private_mb"] = Math.Round(privMb, 1),
                ["unity_alloc_mb"] = Math.Round(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576.0, 1),
                ["unity_reserved_mb"] = Math.Round(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576.0, 1),
                ["mono_used_mb"] = Math.Round(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576.0, 1),
                ["mono_heap_mb"] = Math.Round(UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() / 1048576.0, 1),
                ["textures"] = tex.Length, ["tex_megapixels"] = Math.Round(texPx / 1000000.0, 2), ["tex_big"] = texBig,
                ["sprites"] = sprites.Length, ["materials"] = mats.Length, ["audioclips"] = clips.Length,
                ["gameobjects"] = gos.Length, ["gameobjects_active"] = activeGos,
            };
        }

        private static int R1162PreviewRotation(BuildManager bm)
        {
            if (bm == null) return 0;
            FieldInfo f = typeof(BuildManager).GetField("previewOrientation", F9Inst);
            return f != null ? Convert.ToInt32(f.GetValue(bm)) & 1 : 0;
        }

        private bool R1162FindCell(string id, int nearX, int nearY, out int fx, out int fy)
        {
            fx = fy = -1;
            BuildingData data = R5Data.DataFor(id, false);
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (data == null || r3 == null || ui == null || ui.bm == null) return false;
            GridSystem grid = ui.bm.GetGrid();
            if (grid == null) return false;
            Vector2Int fp = R56Storefront.Footprint(data, 0);
            Vector2Int fp2 = R56Storefront.Footprint(data, 1);
            int useW = Mathf.Max(fp.x, fp2.x), useH = Mathf.Max(fp.y, fp2.y);
            float best = 1e12f;
            for (int pass = 0; pass < 2 && fx < 0; pass++)
            {
                for (int y = 2; y + useH < grid.height - 2; y++)
                {
                    for (int x = 2; x + useW < grid.width - 2; x++)
                    {
                        float dx = x + useW * 0.5f - nearX, dy = y + useH * 0.5f - nearY;
                        float d = dx * dx + dy * dy;
                        if (d >= best) continue;
                        if (!r3.CanPlaceBuildingRot(data, x, y, 0)) continue;
                        if (pass == 0 && !r3.CanPlaceBuildingRot(data, x, y, 1)) continue;
                        best = d; fx = x; fy = y;
                    }
                }
            }
            return fx >= 0;
        }

        private Vector2 R1162PreviewAt(BuildManager bm, int px, int py, int w, int h)
        {
            Vector2 sp = T7CellScreen(px + w / 2, py + h / 2);
            bm.ExternalSetPreviewAt(sp);
            if (bm.HasPreview && (bm.PreviewCell.x != px || bm.PreviewCell.y != py))
            {
                Vector2Int off = bm.PreviewCell - new Vector2Int(px, py);
                Vector2 sp2 = T7CellScreen(px + w / 2 - off.x, py + h / 2 - off.y);
                bm.ExternalSetPreviewAt(sp2);
                if (bm.HasPreview && (bm.PreviewCell.x == px && bm.PreviewCell.y == py)) return sp2;
            }
            return sp;
        }

        private IEnumerator RunR1162Build8()
        {
            Application.runInBackground = true;
            yield return T7ContinueFromMenu();
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            yield return WaitReal(0.4f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildManager bm = BuildManager.Instance;
            Check("b8 loaded natural save", gm != null && r3 != null && r3.engine != null && bm != null && gm.CurrentState == GameState.Normal,
                "state=" + (gm != null ? gm.CurrentState.ToString() : "null") + " day=" + (gm != null ? gm.day : -1)
                + " funds=" + (r3 != null && r3.engine != null ? r3.engine.funds.ToString("0.00") : "-"));
            if (gm == null || r3 == null || r3.engine == null || bm == null) yield break;
            ER3Engine e = r3.engine;
            GridSystem grid = bm.GetGrid();
            yield return R6OpenCatalog();
            Check("b8 catalog opened with build button", ui.catalog.IsOpen, "open=" + ui.catalog.IsOpen);
            yield return F9CloseCatalog();
            int startFunds = (int)Math.Floor(e.funds);
            var report = new List<object>();
            int okCount = 0;
            string idsArg = ArgOf(Environment.GetCommandLineArgs(), "-r1162ids");
            string[] buildIds = string.IsNullOrEmpty(idsArg) ? R1162Build8Ids : idsArg.Split(',');
            foreach (string id in buildIds)
            {
                ER3BuildingDef def = e.Def(id);
                BuildingData data = R5Data.DataFor(id, false);
                var row = new Dictionary<string, object> { ["id"] = id, ["day"] = gm.day };
                float tg0 = Time.unscaledTime;
                Check("b8 data " + id, def != null && data != null && data.prefab != null, "def=" + (def != null) + " prefab=" + (data != null && data.prefab != null));
                if (def == null || data == null || data.prefab == null) { report.Add(row); continue; }
                row["name"] = def.name; row["cfg_cost"] = def.cost; row["cfg_day"] = def.day;
                row["size"] = def.w + "x" + def.h; row["funds_before"] = Math.Round(e.funds, 2);
                bool unlockedDef = e.Unlocked(id);
                row["unlocked"] = unlockedDef;
                Check("b8 unlocked " + id, unlockedDef && def.day <= gm.day, "day=" + gm.day + " unlock=" + def.day);
                if (!ui.catalog.IsOpen) yield return R6OpenCatalog();
                yield return F9GotoCard(id, false);
                Check("b8 card found " + id, f9CardOk, "idx=" + f9CardIdx + " cat=" + ui.catalog.SelectedCat + " page=" + ui.catalog.SelectedPage);
                if (!f9CardOk) { row["status"] = "card_missing"; report.Add(row); yield return R6OpenCatalog(); continue; }
                string cid; bool unl; double cost;
                bool itemOk = ui.catalog.TryGetCardItem(f9CardIdx, out cid, out unl, out cost);
                row["card_id"] = cid; row["card_unlocked"] = unl; row["card_cost"] = cost;
                Check("b8 card matches " + id, itemOk && cid == id && unl && Math.Abs(cost - def.cost) < 0.01, "cid=" + cid + " unl=" + unl + " cost=" + cost);
                yield return ShotWin("build8_" + id + "_card.png");
                Vector2 infoBtn;
                bool gotInfo = ui.catalog.TryGetInfoBtnCenterSafe(f9CardIdx, out infoBtn);
                if (gotInfo)
                {
                    ClickSafe("b8-info-" + id, infoBtn);
                    yield return WaitReal(0.4f);
                    row["info_open"] = ui.catalog.InfoOpen;
                    row["info_title"] = ui.catalog.InfoTitle ?? "";
                    row["info_text"] = ui.catalog.InfoText ?? "";
                    Check("b8 info popup " + id, ui.catalog.InfoOpen && (ui.catalog.InfoText ?? "").Contains("效果：") && (ui.catalog.InfoText ?? "").Contains("解锁：") && (ui.catalog.InfoText ?? "").Contains("占地："),
                        "open=" + ui.catalog.InfoOpen + " text=" + (ui.catalog.InfoText ?? "").Replace("\n", " / "));
                    yield return ShotWin("build8_" + id + "_info.png");
                    Vector2 infoClose;
                    if (ui.catalog.TryGetInfoCloseCenterSafe(out infoClose)) ClickSafe("b8-info-close-" + id, infoClose);
                    yield return WaitReal(0.35f);
                }
                else { Check("b8 info button " + id, false, "no info button"); }
                float fundWait0 = Time.unscaledTime;
                while (gm.CurrentState == GameState.Normal && e.funds + 1e-6 < def.cost && Time.unscaledTime - fundWait0 < 50f) yield return null;
                row["waited_for_funds_s"] = Math.Round(Time.unscaledTime - fundWait0, 1);
                double before = e.funds;
                double spendBefore = e.day_stats != null && e.day_stats.ContainsKey("spend") ? Convert.ToDouble(e.day_stats["spend"]) : 0.0;
                if (e.funds + 1e-6 < def.cost)
                {
                    row["status"] = "insufficient_funds";
                    row["need"] = def.cost; row["have"] = Math.Round(e.funds, 2);
                    Check("b8 affordable " + id, false, "need=" + def.cost + " have=" + e.funds.ToString("0.00"));
                    yield return F9CloseCatalog();
                    report.Add(row);
                    continue;
                }
                Vector2 cardC;
                if (!ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cardC)) { Check("b8 card center " + id, false); yield return F9CloseCatalog(); report.Add(row); continue; }
                ClickSafe("b8-card-" + id, cardC);
                yield return WaitReal(0.55f);
                bool sel = ui.placement.CurrentMode == R5PlacementUi.Mode.Place && bm.SelectedBuilding != null && bm.SelectedBuilding.name == id && gm.CurrentState == GameState.Building;
                row["selected"] = sel;
                Check("b8 select " + id, sel, "mode=" + ui.placement.CurrentMode + " sel=" + (bm.SelectedBuilding != null ? bm.SelectedBuilding.name : "null") + " state=" + gm.CurrentState);
                if (!sel) { yield return F9CancelPlacement(); report.Add(row); continue; }
                int fx = e.fountain != null ? e.fountain.x : 10, fy = e.fountain != null ? e.fountain.y : 10;
                int px, py;
                bool gotCell = R1162FindCell(id, fx, fy, out px, out py);
                Check("b8 cell " + id, gotCell, "px=" + px + "," + py);
                if (!gotCell) { yield return F9CancelPlacement(); report.Add(row); continue; }
                row["cell"] = px + "," + py;
                R114SetCamera(grid, px + def.w * 0.5f, py + def.h * 0.5f, 5.2f);
                yield return null; yield return null; yield return WaitReal(0.25f);
                Vector2 center = R1162PreviewAt(bm, px, py, def.w, def.h);
                yield return WaitReal(0.3f);
                bool prevOk = bm.HasPreview && bm.PreviewCell.x == px && bm.PreviewCell.y == py && bm.PreviewCanBuild;
                row["preview_ok"] = prevOk;
                Check("b8 preview " + id, prevOk, "cell=" + bm.PreviewCell.x + "," + bm.PreviewCell.y + " can=" + bm.PreviewCanBuild + " deny=" + bm.PreviewDenyReason);
                if (!prevOk) { yield return F9CancelPlacement(); report.Add(row); continue; }
                int rot0 = R1162PreviewRotation(bm);
                row["preview_rot_before"] = rot0;
                Vector2 rotC;
                bool hasRot = ui.placement.TryGetChipCenterSafe("rotate", out rotC);
                row["rotate_chip"] = hasRot;
                if (hasRot)
                {
                    ClickSafe("b8-rotate-" + id, rotC);
                    yield return WaitReal(0.35f);
                    center = R1162PreviewAt(bm, px, py, def.w, def.h);
                    yield return WaitReal(0.35f);
                    int rot1 = R1162PreviewRotation(bm);
                    row["preview_rot_after"] = rot1;
                    row["rotate_ok"] = rot1 != rot0 && bm.PreviewCell.x == px && bm.PreviewCell.y == py;
                    Check("b8 rotate " + id, rot1 != rot0 && bm.PreviewCell.x == px && bm.PreviewCell.y == py, "rot " + rot0 + "->" + rot1 + " cell=" + bm.PreviewCell.x + "," + bm.PreviewCell.y);
                }
                else
                {
                    Check("b8 rotate " + id + " (single-orientation prefab, rotate chip inactive)", true, "no rotate chip");
                }
                yield return ShotWin("build8_" + id + "_preview.png");
                double f0 = e.funds;
                float tf0 = Time.unscaledTime;
                Vector2 confC;
                bool gotConf = BoundsCenter("placement.confirm", out confC);
                row["confirm_bounds"] = gotConf;
                if (!gotConf) { Check("b8 confirm bounds " + id, false); yield return F9CancelPlacement(); report.Add(row); continue; }
                ClickSafe("b8-confirm-" + id, confC);
                yield return WaitReal(0.6f);
                ER3Building nb = null;
                foreach (ER3Building b in e.buildings) if (b.bid == id && b.x == px && b.y == py) { nb = b; break; }
                bool placed = nb != null && Math.Abs(nb.paid - def.cost) < 1e-6 && nb.state == 0;
                row["placed"] = placed; row["uid"] = nb != null ? nb.uid : -1;
                row["paid"] = nb != null ? nb.paid : 0.0;
                row["engine_rot"] = nb != null ? nb.rot : -1;
                double spendAfter = e.day_stats != null && e.day_stats.ContainsKey("spend") ? Convert.ToDouble(e.day_stats["spend"]) : 0.0;
                row["spend_delta"] = Math.Round(spendAfter - spendBefore, 2);
                Check("b8 placed+charged " + id, placed && Math.Abs((spendAfter - spendBefore) - def.cost) < 1e-6 && gm.CurrentState == GameState.Normal,
                    "placed=" + placed + " state=" + (nb != null ? nb.state : -1) + " spendDelta=" + (spendAfter - spendBefore) + " gm=" + gm.CurrentState + " fundsDelta=" + (e.funds - f0).ToString("0.00"));
                if (!placed) { report.Add(row); continue; }
                int uid = nb.uid;
                float tw = 0f;
                while (tw < 9f && nb.state == 0) { tw += Time.unscaledDeltaTime; yield return null; }
                bool done = nb.state == 1;
                row["construction_s"] = Math.Round(tw, 2);
                Check("b8 construction complete " + id, done, "state=" + nb.state + " after=" + tw.ToString("0.0") + "s");
                BuildingInstance inst = r3.InstanceForUid(uid);
                Check("b8 instance bound " + id, inst != null && inst.GetBuildingData() != null && inst.GetBuildingData().name == id, "inst=" + (inst != null));
                yield return null; yield return null; yield return WaitReal(0.3f);
                yield return ShotWin("build8_" + id + "_placed.png");
                R114SetCamera(grid, px + def.w * 0.5f, py + def.h * 0.5f, 4.4f);
                yield return null; yield return null; yield return WaitReal(0.3f);
                Vector2 tapPt = T7CellScreen(px + def.w / 2, py + def.h / 2);
                bool detailOpen = false;
                float[][] tapFrac = new float[][]
                {
                    new float[] { 0.5f, 0.5f }, new float[] { 0.25f, 0.25f }, new float[] { 0.75f, 0.75f },
                    new float[] { 0.25f, 0.75f }, new float[] { 0.75f, 0.25f },
                };
                for (int ti = 0; ti < tapFrac.Length && !detailOpen; ti++)
                {
                    tapPt = T7CellScreen(px + Mathf.Max(0, (int)(def.w * tapFrac[ti][0])), py + Mathf.Max(0, (int)(def.h * tapFrac[ti][1])));
                    yield return R1162Tap(tapPt, 92 + ti);
                    detailOpen = ui.detail.IsOpen && ui.detail.Uid == uid;
                    if (!detailOpen && ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.25f); }
                }
                row["detail_open"] = detailOpen;
                row["detail_title"] = ui.detail.TitleText ?? "";
                Check("b8 detail " + id, detailOpen && (ui.detail.TitleText ?? "").Length > 0, "open=" + ui.detail.IsOpen + " uid=" + ui.detail.Uid + " title=" + ui.detail.TitleText);
                yield return ShotWin("build8_" + id + "_detail.png");
                // save round-trip while built
                gm.SaveGameState();
                yield return null;
                Dictionary<string, object> engState;
                Dictionary<string, Dictionary<string, object>> savedRows = R6SavedRows(out engState);
                Dictionary<string, object> savedRow;
                bool savedOk = savedRows.TryGetValue(uid.ToString(), out savedRow) && savedRow != null
                    && J.Int(savedRow, "x") == px && J.Int(savedRow, "y") == py && J.Str(savedRow, "bid") == id;
                row["save_roundtrip"] = savedOk;
                Check("b8 save roundtrip " + id, savedOk, "rows=" + savedRows.Count + " uid=" + uid);
                // move via detail.move button
                Vector2 mvC = Vector2.zero;
                bool gotMv = detailOpen && BoundsCenter("detail.move", out mvC);
                if (gotMv)
                {
                    ClickSafe("b8-detail-move-" + id, mvC);
                    yield return WaitReal(0.55f);
                    Check("b8 move mode " + id, bm.IsInMoveMode && ui.placement.CurrentMode == R5PlacementUi.Mode.Move, "inMove=" + bm.IsInMoveMode + " mode=" + ui.placement.CurrentMode);
                    BuildingInstance minst = r3.InstanceForUid(uid);
                    int tx = -1, ty = -1, bestD = int.MaxValue;
                    for (int r = 1; r <= 18 && tx < 0; r++)
                    {
                        for (int dy = -r; dy <= r && tx < 0; dy++)
                            for (int dx = -r; dx <= r && tx < 0; dx++)
                            {
                                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                                int cx = px + dx, cy = py + dy;
                                if (minst == null || !r3.CanMoveTo(minst, cx, cy)) continue;
                                int d = dx * dx + dy * dy;
                                if (d < bestD) { bestD = d; tx = cx; ty = cy; }
                            }
                    }
                    if (tx >= 0)
                    {
                        R114SetCamera(grid, (px + tx) * 0.5f + def.w / 2, (py + ty) * 0.5f + def.h / 2, 8.5f);
                        yield return null; yield return null; yield return WaitReal(0.3f);
                        Vector2 dst = T7CellScreen(tx, ty);
                        ui.touch.InjectDown(95, dst);
                        yield return null; yield return null;
                        if (bm.IsCarrying && (bm.CarriedTarget.x != tx || bm.CarriedTarget.y != ty))
                        {
                            Vector2Int off = bm.CarriedTarget - new Vector2Int(tx, ty);
                            dst = T7CellScreen(tx - off.x, ty - off.y);
                        }
                        ui.touch.InjectMove(95, dst + new Vector2(4f, 0f)); yield return null;
                        ui.touch.InjectMove(95, dst); yield return null; yield return WaitReal(0.25f);
                        ui.touch.InjectUp(95, dst);
                        yield return WaitReal(0.3f);
                        Vector2 ci;
                        bool gotCi = BoundsCenter("placement.confirm", out ci);
                        if (gotCi) { ClickSafe("b8-move-confirm-" + id, ci); yield return WaitReal(0.65f); }
                        ER3Building moved = null;
                        e.by_uid.TryGetValue(uid, out moved);
                        bool movedOk = moved != null && moved.x == tx && moved.y == ty;
                        row["move_to"] = tx + "," + ty;
                        row["move_ok"] = movedOk;
                        Check("b8 move " + id, movedOk, "got=" + (moved != null ? moved.x + "," + moved.y : "null") + " want=" + tx + "," + ty + " confirm=" + gotCi);
                        if (movedOk) { px = tx; py = ty; }
                    }
                    else { Check("b8 move cell " + id, false); }
                    if (ui.placement.CurrentMode != R5PlacementUi.Mode.None) { ui.CancelPlacement(); yield return WaitReal(0.35f); }
                }
                else { Check("b8 detail move button " + id, false, "detailOpen=" + detailOpen); }
                // demolish via detail.demolish -> modal confirm
                float tbm0 = Time.unscaledTime;
                R114SetCamera(grid, px + def.w * 0.5f, py + def.h * 0.5f, 4.4f);
                yield return null; yield return null; yield return WaitReal(0.3f);
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.25f); }
                bool demDetail = false;
                for (int ti = 0; ti < tapFrac.Length && !demDetail; ti++)
                {
                    tapPt = T7CellScreen(px + Mathf.Max(0, (int)(def.w * tapFrac[ti][0])), py + Mathf.Max(0, (int)(def.h * tapFrac[ti][1])));
                    yield return R1162Tap(tapPt, 96 + ti);
                    demDetail = ui.detail.IsOpen && ui.detail.Uid == uid;
                    if (!demDetail && ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
                }
                Vector2 dmC = Vector2.zero;
                bool gotDm = demDetail && BoundsCenter("detail.demolish", out dmC);
                if (gotDm)
                {
                    double refundBefore = e.day_stats != null && e.day_stats.ContainsKey("refund") ? Convert.ToDouble(e.day_stats["refund"]) : 0.0;
                    ClickSafe("b8-detail-demolish-" + id, dmC);
                    float dw = 0f;
                    while (dw < 2f && !bm.IsInDemolishMode) { dw += Time.unscaledDeltaTime; yield return null; }
                    yield return R1162Tap(tapPt, 97);
                    Vector2 modalC;
                    bool gotModal = ui.placement.TryGetModalCenterSafe(true, out modalC);
                    Check("b8 demolish mode " + id, bm.IsInDemolishMode || ui.placement.ModalOpen || gotModal, "inDem=" + bm.IsInDemolishMode + " mode=" + ui.placement.CurrentMode + " modal=" + ui.placement.ModalOpen);
                    Check("b8 demolish modal " + id, gotModal, "modal=" + gotModal + " toast=" + ui.LastToast);
                    if (gotModal)
                    {
                        yield return ShotWin("build8_" + id + "_demolish_modal.png");
                        ClickSafe("b8-demolish-confirm-" + id, modalC);
                        yield return WaitReal(0.7f);
                    }
                    bool gone = !e.by_uid.ContainsKey(uid) && r3.InstanceForUid(uid) == null;
                    double refundAfter = e.day_stats != null && e.day_stats.ContainsKey("refund") ? Convert.ToDouble(e.day_stats["refund"]) : 0.0;
                    double refundGot = refundAfter - refundBefore;
                    bool refundOk = Math.Abs(refundGot - def.cost * 0.7) < 0.01;
                    row["demolish_ok"] = gone;
                    row["refund"] = Math.Round(refundGot, 2);
                    row["refund_expected"] = Math.Round(def.cost * 0.7, 2);
                    Check("b8 demolish+refund " + id, gone && refundOk, "gone=" + gone + " refund=" + refundGot.ToString("0.00") + " expect=" + (def.cost * 0.7).ToString("0.00") + " modal=" + gotModal + " mode=" + ui.placement.CurrentMode);
                }
                else { Check("b8 detail demolish button " + id, false, "detailOpen=" + ui.detail.IsOpen + " inDem=" + bm.IsInDemolishMode); }
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.3f); }
                if (ui.placement.CurrentMode != R5PlacementUi.Mode.None || gm.CurrentState != GameState.Normal) { ui.CancelPlacement(); yield return WaitReal(0.3f); }
                bool rowOk = rowOkOf(row);
                row["status"] = rowOk ? "ok" : "check_failed";
                if (rowOk) okCount++;
                row["seconds"] = Math.Round(Time.unscaledTime - tg0, 1);
                report.Add(row);
                Debug.Log("[R1162B8] " + id + " status=" + row["status"] + " sec=" + row["seconds"]);
            }
            Check("b8 all eight ok", okCount == buildIds.Length, "ok=" + okCount + "/" + buildIds.Length + " ids=" + string.Join(",", buildIds) + " startFunds=" + startFunds + " endFunds=" + e.funds.ToString("0.00"));
            R6Write("build8_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r1162-build8-1", ["day"] = gm.day, ["rows"] = report, ["ok"] = okCount,
                ["start_funds"] = startFunds, ["end_funds"] = Math.Round(e.funds, 2), ["pop"] = e.TotalPop(),
            });
            yield return ShotWin("build8_final_town.png");
            yield return WaitReal(0.2f);
        }

        private static bool rowOkOf(Dictionary<string, object> row)
        {
            object v;
            if (!row.TryGetValue("placed", out v) || !(bool)v) return false;
            if (!row.TryGetValue("detail_open", out v) || !(bool)v) return false;
            if (!row.TryGetValue("save_roundtrip", out v) || !(bool)v) return false;
            if (!row.TryGetValue("move_ok", out v) || !(bool)v) return false;
            if (!row.TryGetValue("demolish_ok", out v) || !(bool)v) return false;
            return true;
        }

        private IEnumerator RunR1162Cycles()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            int rounds = 3;
            string rs = ArgOf(Environment.GetCommandLineArgs(), "-r1162rounds");
            int rv;
            if (rs != null && int.TryParse(rs, out rv) && rv > 0) rounds = rv;
            var log = new List<object>();
            var mem = R1162Mem("boot");
            log.Add(mem);
            for (int round = 1; round <= rounds; round++)
            {
                yield return T7ContinueFromMenu();
                yield return WaitActive(30f);
                if (cam == null) cam = Camera.main;
                if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
                yield return WaitReal(0.5f);
                GameManager gm = GameManager.Instance;
                EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
                var m0 = R1162Mem("r" + round + "_management");
                m0["round"] = round; m0["day"] = gm != null ? gm.day : -1;
                m0["funds"] = r3 != null && r3.engine != null ? Math.Round(r3.engine.funds, 2) : null;
                m0["buildings"] = r3 != null && r3.engine != null ? r3.engine.buildings.Count : -1;
                log.Add(m0);
                Check("cy round " + round + " management entered", gm != null && r3 != null && r3.engine != null && gm.CurrentState == GameState.Normal,
                    "day=" + (gm != null ? gm.day : -1) + " state=" + (gm != null ? gm.CurrentState.ToString() : "-") + " b=" + (r3 != null && r3.engine != null ? r3.engine.buildings.Count : -1));
                if (gm == null || r3 == null || r3.engine == null) break;
                int dayBefore = gm.day;
                Time.timeScale = 1f;
                float uw0 = Time.unscaledTime;
                while ((ui == null || !ui.Active) && gm.day < 10 && gm.CurrentState != GameState.Finale && Time.unscaledTime - uw0 < 20f) yield return null;
                for (int g = 0; g < 8 && ui != null && ui.Active && ui.SpeedIndex != 2 && !ui.PausedNow; g++) { ui.CycleSpeed(); yield return null; }
                Debug.Log("[R1162Cy] pre-wait active=" + (ui != null && ui.Active) + " paused=" + (ui != null && ui.PausedNow) + " speedIdx=" + (ui != null ? ui.SpeedIndex : -1) + " ts=" + Time.timeScale + " rem=" + gm.DayTimeRemaining.ToString("0.0") + " state=" + gm.CurrentState);
                float bw = 0f;
                R7BattleController c = null;
                while (bw < 150f && (c = R7BattleController.Instance) == null)
                {
                    bw += Time.unscaledDeltaTime;
                    yield return null;
                    if (ui != null && ui.dayIntro.Visible && ui.dayIntro.Elapsed > 0.25f) ui.dayIntro.Skip();
                    if (gm.CurrentState == GameState.Finale && ui != null && ui.Active && ui.SpeedIndex != 2 && !ui.PausedNow) { ui.CycleSpeed(); yield return null; }
                }
                Check("cy round " + round + " battle started", c != null, "wait=" + bw.ToString("0.0") + " day=" + gm.day + " state=" + gm.CurrentState);
                if (c == null) break;
                var m1 = R1162Mem("r" + round + "_battle_start");
                m1["round"] = round; log.Add(m1);
                float deadline = Time.unscaledTime + 600f;
                bool midTaken = false;
                while (Time.unscaledTime < deadline && !c.finished)
                {
                    yield return null;
                    if (!midTaken && c.sim != null && c.sim.now >= 15.0)
                    {
                        midTaken = true;
                        var m1b = R1162Mem("r" + round + "_battle_mid");
                        m1b["round"] = round; m1b["sim_now"] = Math.Round(c.sim.now, 1);
                        log.Add(m1b);
                    }
                }
                Check("cy round " + round + " battle finished", c.finished && c.summary != null, "finished=" + c.finished + " outcome=" + (c.summary != null ? c.summary.outcome : "null"));
                if (!c.finished) break;
                var m2 = R1162Mem("r" + round + "_battle_end");
                m2["round"] = round; m2["outcome"] = c.summary.outcome; m2["ending"] = c.summary.ending;
                m2["duration"] = c.summary.durationSeconds; m2["real_s"] = c.battleRealSeconds;
                m2["destroyed"] = c.summary.buildingsDestroyed; m2["total"] = c.summary.buildingsTotal;
                log.Add(m2);
                var ev = new R7EndingView();
                yield return R7WaitEnding(c, ev);
                var m3 = R1162Mem("r" + round + "_ending");
                m3["round"] = round; m3["title"] = ev.title;
                log.Add(m3);
                Check("cy round " + round + " ending shown", !string.IsNullOrEmpty(ev.title), "title=" + ev.title);
                yield return WaitReal(0.6f);
                Button retBtn = ev.retBtn;
                bool clicked = retBtn != null && F9ClickButton(retBtn, "cy-return" + round);
                if (!clicked && retBtn != null) { retBtn.onClick.Invoke(); clicked = true; }
                if (ev.neutral) { Button b = F9FindButtonByText("回到主菜单"); if (b != null) F9ClickButton(b, "cy-return-neutral" + round); }
                yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline", 25f);
                yield return WaitReal(1.2f);
                var m4 = R1162Mem("r" + round + "_menu");
                m4["round"] = round;
                log.Add(m4);
                Check("cy round " + round + " back to menu", SceneManager.GetActiveScene().name == "MainMenu_Waterline", "scene=" + SceneManager.GetActiveScene().name);
                Debug.Log("[R1162Cy] round=" + round + " dayBefore=" + dayBefore + " outcome=" + m2["outcome"] + " dur=" + m2["duration"]);
            }
            R6Write("cycles_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r1162-cycles-1", ["rounds"] = rounds, ["samples"] = log,
                ["real_unchanged_guard"] = "checked by runner",
            });
            yield return WaitReal(0.2f);
        }

        // R11.7.1 全流程切换计时：单一连续秒表，不中途重置；记录内存样本。
        private IEnumerator RunR1171Perf()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var tp = new List<object>();
            var mem = new List<object>();
            System.Action<string, string> mark = (name, extra) =>
            {
                tp.Add(new Dictionary<string, object> { ["tp"] = name, ["t_ms"] = Math.Round(sw.Elapsed.TotalMilliseconds, 1), ["extra"] = extra ?? "" });
                var m = R1162Mem("perf_" + name); m["t_ms"] = Math.Round(sw.Elapsed.TotalMilliseconds, 1); mem.Add(m);
            };
            float w0 = Time.unscaledTime;
            while (SceneManager.GetActiveScene().name != "MainMenu_Waterline" && Time.unscaledTime - w0 < 20f) yield return null;
            yield return WaitReal(0.5f);
            mark("T0_menu", SceneManager.GetActiveScene().name);
            yield return T7ContinueFromMenu();
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            yield return WaitReal(0.5f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            Check("perf management entered", gm != null && r3 != null && r3.engine != null && gm.CurrentState == GameState.Normal, "day=" + (gm != null ? gm.day : -1));
            if (gm == null || r3 == null || r3.engine == null) yield break;
            mark("T1_management", "day=" + gm.day + " buildings=" + r3.engine.buildings.Count);
            int day0 = gm.day;
            bool t2 = false, t3 = false;
            Time.timeScale = 1f;
            float uw0 = Time.unscaledTime;
            while ((ui == null || !ui.Active) && gm.day < 10 && gm.CurrentState != GameState.Finale && Time.unscaledTime - uw0 < 20f) yield return null;
            for (int g = 0; g < 8 && ui != null && ui.Active && ui.SpeedIndex != 2 && !ui.PausedNow; g++) { ui.CycleSpeed(); yield return null; }
            float bw = 0f;
            R7BattleController c = null;
            while (bw < 600f && (c = R7BattleController.Instance) == null)
            {
                bw += Time.unscaledDeltaTime;
                yield return null;
                if (!t2 && gm.day > day0) { t2 = true; mark("T2_day_transition", "day=" + gm.day); }
                if (!t3 && (gm.day >= 10 || gm.CurrentState == GameState.Finale)) { t3 = true; mark("T3_finale_start", "day=" + gm.day + " state=" + gm.CurrentState); }
                if (ui != null && ui.dayIntro.Visible && ui.dayIntro.Elapsed > 0.25f) ui.dayIntro.Skip();
                if (gm.CurrentState == GameState.Finale && ui != null && ui.Active && ui.SpeedIndex != 2 && !ui.PausedNow) { ui.CycleSpeed(); yield return null; }
            }
            if (!t2) mark("T2_day_transition", "not_reached");
            if (!t3) mark("T3_finale_start", "not_reached");
            Check("perf battle started", c != null, "wait=" + bw.ToString("0.0"));
            if (c == null) yield break;
            float iw = 0f;
            while (iw < 30f && !c.initialized) { iw += Time.unscaledDeltaTime; yield return null; }
            mark("T4_battle_ready", "initialized=" + c.initialized + " initMs=" + c.initMs.ToString("0.0"));
            float deadline = Time.unscaledTime + 600f;
            while (Time.unscaledTime < deadline && !c.finished) yield return null;
            Check("perf battle finished", c.finished && c.summary != null, "finished=" + c.finished);
            if (!c.finished) yield break;
            mark("T5_battle_end", "outcome=" + c.summary.outcome + " real=" + c.battleRealSeconds.ToString("0.0"));
            var ev = new R7EndingView();
            yield return R7WaitEnding(c, ev);
            mark("T6_ending", "title=" + ev.title);
            yield return WaitReal(0.6f);
            Button retBtn = ev.retBtn;
            bool clicked = retBtn != null && F9ClickButton(retBtn, "perf-return");
            if (!clicked && retBtn != null) { retBtn.onClick.Invoke(); clicked = true; }
            if (ev.neutral) { Button b = F9FindButtonByText("回到主菜单"); if (b != null) F9ClickButton(b, "perf-return-neutral"); }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline", 25f);
            yield return WaitReal(1.2f);
            mark("T7_menu_return", SceneManager.GetActiveScene().name);
            yield return T7ContinueFromMenu();
            yield return WaitActive(30f);
            yield return WaitReal(0.5f);
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance;
            mark("T8_restart_management", "day=" + (gm != null ? gm.day : -1) + " state=" + (gm != null ? gm.CurrentState.ToString() : "-"));
            Check("perf restart management", gm != null && r3 != null && r3.engine != null && gm.CurrentState == GameState.Normal, "state=" + (gm != null ? gm.CurrentState.ToString() : "null"));
            R6Write("r1171_perf_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r1171-perf-1", ["note"] = "single continuous stopwatch from scenario start; no mid-way reset",
                ["timepoints"] = tp, ["memory"] = mem, ["total_ms"] = Math.Round(sw.Elapsed.TotalMilliseconds, 1),
            });
            yield return WaitReal(0.2f);
        }

        // 文件快照战斗：用于配对布局/分支实验，不经过正式经济入口。
        private IEnumerator RunR1162BattleFile()
        {
            Application.runInBackground = true;
            Time.timeScale = 0f;
            string snapPath = ArgOf(Environment.GetCommandLineArgs(), "-r7snapfile");
            Check("bf snap path", !string.IsNullOrEmpty(snapPath) && File.Exists(snapPath), snapPath ?? "null");
            if (string.IsNullOrEmpty(snapPath) || !File.Exists(snapPath)) yield break;
            float wait = 0f;
            while (wait < 12f && (BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null))
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            GameManager gm = GameManager.Instance;
            Day10.Snapshot snap = null;
            string err = null;
            try { snap = Day10.Snapshot.Load(File.ReadAllText(snapPath)); }
            catch (Exception ex) { err = ex.Message; }
            Check("bf snapshot parsed", snap != null, err ?? ("id=" + (snap != null ? snap.id : "") + " n=" + (snap != null ? snap.buildings.Count : 0)));
            if (snap == null || gm == null) yield break;
            var stats = new Dictionary<string, object> { ["source"] = "file:" + Path.GetFileName(snapPath) };
            int spawned = R7FixtureTown.Build(snap, stats);
            stats["file_spawned"] = spawned;
            stats["file_buildings"] = snap.buildings.Count;
            stats["file_population"] = snap.populationTotal ?? 0;
            stats["file_plaza_cells"] = snap.plazaCellsFlat != null ? snap.plazaCellsFlat.Count : 0;
            stats["file_heart"] = snap.hasHeartOfSea;
            gm.day = 10;
            gm.population = snap.populationTotal ?? 0;
            gm.UpdateGameState(GameState.Finale);
            var flowGo = new GameObject("[R7Day10Flow]");
            var flow = flowGo.AddComponent<R7Day10Flow>();
            flow.BeginWithSnapshot(snap, "file:" + snap.id, stats, false);
            Time.timeScale = 1f;
            R7BattleController c = null;
            float w0 = Time.unscaledTime;
            while (Time.unscaledTime - w0 < 45f && (c = R7BattleController.Instance) == null) yield return null;
            Check("bf battle controller started", c != null, "state=" + gm.CurrentState);
            if (c == null) { T7WriteReportDict("battle", T7BaseReport("battle_file_nocontroller")); yield break; }
            bool shotA = false, shotB = false;
            int maxViews = 0, maxFx = 0;
            float deadline = Time.unscaledTime + 1300f;
            while (Time.unscaledTime < deadline && !c.finished)
            {
                yield return null;
                if (c.world != null)
                {
                    maxViews = Math.Max(maxViews, c.world.ActiveResidentViews);
                    maxFx = Math.Max(maxFx, c.world.ActiveFxCount);
                }
                double now = c.sim != null ? c.sim.now : 0;
                if (!shotA && now >= 8.0) { shotA = true; yield return R7Shot(c, "bf_01_start.png"); }
                if (!shotB && now >= 45.0) { shotB = true; yield return R7Shot(c, "bf_02_mid.png"); }
            }
            Check("bf battle finished", c.finished && c.summary != null, "finished=" + c.finished + " real=" + Math.Round(Time.unscaledTime - w0, 1));
            if (!c.finished) { T7WriteReportDict("battle", T7BaseReport("battle_file_timeout")); yield break; }
            var ev = new R7EndingView();
            yield return R7WaitEnding(c, ev);
            string outcome = c.summary != null ? c.summary.outcome : c.sim.outcome;
            string ending = c.summary != null ? c.summary.ending : "none";
            Check("bf ending presented", !string.IsNullOrEmpty(ev.title), "title=" + ev.title + " outcome=" + outcome + " ending=" + ending);
            yield return WaitReal(1.0f);
            yield return R7Shot(c, "bf_03_ending.png");
            Dictionary<string, object> rep = T7BaseReport("battle");
            rep["file_snapshot"] = snapPath;
            rep["file_stats"] = stats;
            rep["battle"] = R7BattleReportSummary(c, maxViews, maxFx);
            rep["ending"] = new Dictionary<string, object>
            {
                ["title"] = ev.title, ["body"] = ev.body, ["stats_left"] = ev.stats, ["stats_right"] = ev.stats2,
                ["neutral"] = ev.neutral, ["outcome"] = outcome, ["ending"] = ending,
            };
            T7WriteReportDict("battle", rep);
            yield return WaitReal(0.8f);
            Debug.Log("[R1162] battlefile done outcome=" + outcome + " ending=" + ending);
        }
    }
}
