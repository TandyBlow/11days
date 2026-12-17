using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R61 formal R3 economy check: TEMP config, rotated UI footprint/label/anchor, all-32 placement,
    // tile connections/demolish, save/restart, move/cancel.
    public partial class R5ScenarioRunner
    {
        private const string R61FormalExpectFile = "r61_formal_expect.json";
        private int r61fUid = -1, r61fPx = -1, r61fPy = -1;

        private List<R5CatalogItem> R61FormalScenery()
        {
            return R5Data.CatalogItems("scenery", true, false);
        }

        private IEnumerator R61FormalSelectCard(string tag)
        {
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.None)
            {
                ui.CancelPlacement();
                yield return WaitReal(0.25f);
            }
            if (!ui.catalog.IsOpen)
            {
                Vector2 bc;
                for (int i = 0; i < 8 && !ui.catalog.IsOpen; i++)
                {
                    if (BoundsCenter("action.build", out bc)) ClickSafe("r61f-build", bc);
                    yield return WaitReal(0.45f);
                }
            }
            List<R5CatalogItem> items = R61FormalScenery();
            int idx = items.FindIndex(it => it.id == tag);
            if (idx < 0) { Check("r61f card found " + tag, false, "not in scenery catalog " + items.Count); yield break; }
            ui.catalog.OpenAt(4, idx / 5);
            yield return WaitReal(0.4f);
            Vector2 cc;
            if (!ui.catalog.TryGetCardCenterSafe(idx, out cc)) { Check("r61f card center " + tag, false, "idx=" + idx); yield break; }
            ClickSafe("r61f-card-" + tag, cc);
            yield return WaitReal(0.45f);
            Check("r61f select " + tag, ui.placement.CurrentMode == R5PlacementUi.Mode.Place
                && ui.bm.SelectedBuilding != null && ui.bm.SelectedBuilding.name == tag,
                "mode=" + ui.placement.CurrentMode + " sel=" + (ui.bm.SelectedBuilding != null ? ui.bm.SelectedBuilding.name : "null"));
        }

        private bool R61FormalFindCell(string tag, int rot, int nearX, int nearY, out int fx, out int fy, int alsoRot = -1)
        {
            fx = fy = -1;
            BuildingData data = R5Data.DataFor(tag, false);
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            GridSystem grid = ui.bm.GetGrid();
            if (data == null || r3 == null || grid == null) return false;
            Vector2Int fp = R56Storefront.Footprint(data, rot);
            Vector2Int fp2 = alsoRot >= 0 ? R56Storefront.Footprint(data, alsoRot) : fp;
            int useW = Mathf.Max(fp.x, fp2.x), useH = Mathf.Max(fp.y, fp2.y);
            int sx = Mathf.Max(0, nearX - 30), sy = Mathf.Max(0, nearY - 30);
            int ex = Mathf.Min(grid.width - fp.x, nearX + 30), ey = Mathf.Min(grid.height - fp.y, nearY + 30);
            for (int r = 1; r <= 30 && fx < 0; r++)
            {
                for (int dy = -r; dy <= r && fx < 0; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        int x = nearX + dx, y = nearY + dy;
                        if (x < sx || y < sy || x > ex || y > ey) continue;
                        if (!grid.CanBuildArea(x, y, useW, useH)) continue;
                        if (!r3.CanPlaceBuildingRot(data, x, y, rot)) continue;
                        if (alsoRot >= 0 && !r3.CanPlaceBuildingRot(data, x, y, alsoRot)) continue;
                        Vector2 sp = CellPx(x, y);
                        if (sp.x < Screen.width * 0.10f || sp.x > Screen.width * 0.90f
                            || sp.y < Screen.height * 0.20f || sp.y > Screen.height * 0.80f) continue;
                        fx = x; fy = y; return true;
                    }
                }
            }
            return false;
        }

        private bool R61FormalFindSeed(string tag, int[][] offsets, out int sx, out int sy)
        {
            sx = sy = -1;
            BuildingData data = R5Data.DataFor(tag, false);
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            GridSystem grid = ui.bm.GetGrid();
            if (data == null || r3 == null || grid == null) return false;
            int nearX = r3.engine.fountain != null ? r3.engine.fountain.x : grid.width / 2;
            int nearY = r3.engine.fountain != null ? r3.engine.fountain.y : grid.height / 2;
            for (int r = 3; r <= 35 && sx < 0; r++)
            {
                for (int dy = -r; dy <= r && sx < 0; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        int x0 = nearX + dx, y0 = nearY + dy;
                        bool ok = true;
                        foreach (int[] o in offsets)
                        {
                            int x = x0 + o[0], y = y0 + o[1];
                            if (!grid.CanBuildArea(x, y, 1, 1) || !r3.CanPlaceBuildingRot(data, x, y, 0)) { ok = false; break; }
                        }
                        if (!ok) continue;
                        Vector2 sp = CellPx(x0, y0);
                        if (sp.x < Screen.width * 0.10f || sp.x > Screen.width * 0.90f
                            || sp.y < Screen.height * 0.20f || sp.y > Screen.height * 0.80f) continue;
                        sx = x0; sy = y0; return true;
                    }
                }
            }
            return false;
        }

        private IEnumerator R61FormalPlaceRotatedUi(string tag)
        {
            r61fUid = -1; r61fPx = r61fPy = -1;
            int uid, px, py;
            BuildingData data = R5Data.DataFor(tag, false);
            if (data == null) yield break;
            yield return R61FormalSelectCard(tag);
            if (ui.bm.SelectedBuilding == null || ui.bm.SelectedBuilding.name != tag) yield break;
            ER3Engine e = R5Data.Engine;
            int fx = e.fountain != null ? e.fountain.x : 10;
            int fy = e.fountain != null ? e.fountain.y : 10;
            if (!R61FormalFindCell(tag, 0, fx, fy, out px, out py, 1)) { Check("r61f rotated cell " + tag, false, "no cell"); yield break; }
            Vector2 sp = CellPx(px, py);
            ui.bm.ExternalSetPreviewAt(sp);
            yield return WaitReal(0.3f);
            string label0 = ui.placement.LabelText ?? "";
            Vector2 conf0;
            bool gotConf0 = ui.placement.TryGetActionCenterSafe("confirm", out conf0);
            Check("r61f unrotated preview " + tag, ui.bm.HasPreview && ui.bm.PreviewCanBuild
                && ui.bm.PreviewFootprint.x == data.width && ui.bm.PreviewFootprint.y == data.height,
                "fp=" + ui.bm.PreviewFootprint + " can=" + ui.bm.PreviewCanBuild + " label=" + label0);
            Vector2 rc;
            bool chip = ui.placement.TryGetChipCenterSafe("rotate", out rc);
            Check("r61f rotate chip " + tag, chip);
            if (chip) { ClickSafe("r61f-chip-rotate", rc); yield return WaitReal(0.35f); }
            ui.bm.ExternalSetPreviewAt(sp);
            yield return WaitReal(0.3f);
            Vector2Int want = new Vector2Int(data.height, data.width);
            string label1 = ui.placement.LabelText ?? "";
            Vector2 conf1;
            bool gotConf1 = ui.placement.TryGetActionCenterSafe("confirm", out conf1);
            Check("r61f rotated preview " + tag, ui.bm.HasPreview && ui.bm.PreviewCanBuild
                && ui.bm.PreviewFootprint == want,
                "fp=" + ui.bm.PreviewFootprint + " want=" + want + " can=" + ui.bm.PreviewCanBuild + " reason=" + ui.bm.PreviewDenyReason + " label=" + label1);
            Check("r61f rotated label " + tag, label1.Contains(want.x + "×" + want.y) && !label1.Contains(data.width + "×" + data.height),
                "label=" + label1);
            Check("r61f confirm anchor moved " + tag, gotConf0 && gotConf1 && (conf0 - conf1).sqrMagnitude > 1f,
                "c0=" + conf0 + " c1=" + conf1);
            Vector2 conf;
            if (!BoundsCenter("placement.confirm", out conf)) { Check("r61f confirm bounds " + tag, false); yield break; }
            ClickSafe("r61f-confirm-" + tag, conf);
            yield return WaitReal(0.55f);
            ER3Building found = null;
            foreach (ER3Building b in e.buildings)
                if (b.bid == tag && b.x == px && b.y == py) { found = b; break; }
            uid = found != null ? found.uid : -1;
            r61fUid = uid; r61fPx = px; r61fPy = py;
            R61Decoration dec = FindDec(tag, px, py, ui.bm.GetGrid());
            Check("r61f rotated placed " + tag, found != null && found.w == want.x && found.h == want.y && found.rot == 1 && dec != null,
                "uid=" + uid + " at=" + px + "," + py + " state=" + (found != null ? found.state : -1) + " dec=" + (dec != null));
            if (dec != null)
            {
                SpriteRenderer sr = dec.GetComponent<SpriteRenderer>();
                string got = sr != null && sr.sprite != null ? sr.sprite.name : "";
                Check("r61f rotated sprite " + tag, got == tag + "_o1", "got=" + got);
            }
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.None) { ui.CancelPlacement(); yield return WaitReal(0.25f); }
        }

        private IEnumerator RunR61Formal()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.5f);
            if (ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            Check("r61f isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            GameManager gm = GameManager.Instance;
            Check("r61f r3 formal active", R5Data.R3 && EconomyR3Mode.Enabled && !FreeBuildMode.Active
                && r3 != null && r3.engine != null && gm != null, "r3=" + R5Data.R3 + " free=" + FreeBuildMode.Active);
            if (r3 == null || r3.engine == null) yield break;
            ER3Engine e = r3.engine;
            ER3Config cfg = r3.config;
            Check("r61f catalog 32", cfg.decorations.Count == 32 && EconomyR3Mode.Database.allBuildings.Count == 64,
                "dec=" + cfg.decorations.Count + " db=" + EconomyR3Mode.Database.allBuildings.Count);

            List<R5CatalogItem> d1 = R61FormalScenery();
            int d1R61 = 0, d1Unlocked = 0;
            foreach (R5CatalogItem it in d1)
            {
                if (it.id == null || !it.id.StartsWith("r61_")) continue;
                d1R61++;
                if (it.unlocked) d1Unlocked++;
                if (it.id == "r61_hydrangea_bush" || it.id == "r61_fence_white" || it.id == "r61_red_mailbox" || it.id == "r61_clothesline")
                    Check("r61f day1 unlocked " + it.id, it.unlocked && it.cost == cfg.byId[it.id].cost, "cost=" + it.cost);
                if (it.id == "r61_rose_arch" || it.id == "r61_koi_pool" || it.id == "r61_angel_statue")
                    Check("r61f day1 locked " + it.id, !it.unlocked && !string.IsNullOrEmpty(it.lockReason), "reason=" + it.lockReason);
            }
            Check("r61f day1 catalog 32/7", d1R61 == 32 && d1Unlocked == 7, "r61=" + d1R61 + " unlocked=" + d1Unlocked);
            R5CatalogItem rose0 = d1.Find(it => it.id == "r61_rose_arch");
            R5CatalogItem koi0 = d1.Find(it => it.id == "r61_koi_pool");
            Check("r61f temp prices day1", rose0 != null && rose0.cost == 80 && rose0.unlockDay == 2
                && koi0 != null && koi0.cost == 380 && koi0.unlockDay == 6,
                "rose=" + (rose0 != null ? rose0.cost + "/" + rose0.unlockDay : "null") + " koi=" + (koi0 != null ? koi0.cost + "/" + koi0.unlockDay : "null"));

            yield return PrepareDay(6);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            if (ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            r3 = EconomyR3Runtime.Instance; gm = GameManager.Instance; e = r3 != null ? r3.engine : e;
            if (e == null) { Check("r61f day6 runtime", false); yield break; }
            if (e.day != 6) e.day = 6;
            R6SetFunds(e, 100000);
            r3.SyncHud();
            yield return WaitReal(0.35f);
            List<R5CatalogItem> d6 = R61FormalScenery();
            int d6Unlocked = 0, d6TextOk = 0;
            foreach (R5CatalogItem it in d6)
            {
                if (it.id == null || !it.id.StartsWith("r61_")) continue;
                if (it.unlocked) d6Unlocked++;
                if (!string.IsNullOrEmpty(it.effectText) && it.effectText.Contains("临时配置")) d6TextOk++;
                Check("r61f temp catalog " + it.id, it.cost == cfg.byId[it.id].cost && it.unlockDay == cfg.byId[it.id].day
                    && !it.trueEligible && !it.hasTrue, "cost=" + it.cost + " day=" + it.unlockDay + " text=" + it.effectText);
            }
            Check("r61f day6 catalog unlocked 32", d6Unlocked == 32 && d6TextOk == 32, "unlocked=" + d6Unlocked + " text=" + d6TextOk);

            BuildManager bm = ui.bm;
            GridSystem grid = bm.GetGrid();
            yield return R61FormalPlaceRotatedUi("r61_sunflower_bed");
            int rotUid = r61fUid, rotPx = r61fPx, rotPy = r61fPy;
            if (rotUid > 0)
            {
                ER3Building rb = e.by_uid[rotUid];
                Check("r61f rotated engine occupancy", e.occ[rotPy * e.w + rotPx] == rotUid
                    && e.occ[(rotPy + 1) * e.w + rotPx] == rotUid
                    && e.occ[rotPy * e.w + rotPx + 1] != rotUid,
                    "uid=" + rotUid + " occ=" + e.occ[rotPy * e.w + rotPx] + "," + e.occ[(rotPy + 1) * e.w + rotPx]);
                Check("r61f rotated paid temp", Math.Abs(rb.paid - cfg.byId["r61_sunflower_bed"].cost) < 1e-9, "paid=" + rb.paid);
            }

            // all 32 decorations via formal economy / UI card flow
            var placedRows = new List<object>();
            int placed31 = 0, placedBad = 0;
            foreach (string tag in R61LabRuntime.Tags)
            {
                if (tag == "r61_sunflower_bed" && rotUid > 0) { placedRows.Add(new Dictionary<string, object> { ["id"] = tag, ["uid"] = rotUid, ["x"] = rotPx, ["y"] = rotPy }); continue; }
                bool swap = Array.IndexOf(R61Swaps, tag) >= 0;
                int rot = swap ? 1 : 0;
                yield return R61FormalSelectCard(tag);
                if (bm.SelectedBuilding == null || bm.SelectedBuilding.name != tag) { placedBad++; Check("r61f select all " + tag, false); continue; }
                BuildingData data = R5Data.DataFor(tag, false);
                int fx = e.fountain != null ? e.fountain.x : 10;
                int fy = e.fountain != null ? e.fountain.y : 10;
                int px, py;
                if (!R61FormalFindCell(tag, rot, fx, fy, out px, out py)) { placedBad++; Check("r61f cell " + tag, false, "rot=" + rot); yield return R61FormalCancel(); continue; }
                Vector2 sp = CellPx(px, py);
                bm.ExternalSetPreviewAt(sp);
                yield return WaitReal(0.12f);
                if (rot == 1) { bm.ExternalRotatePreview(); yield return null; bm.ExternalSetPreviewAt(sp); yield return WaitReal(0.12f); }
                bool prev = bm.HasPreview && bm.PreviewCell.x == px && bm.PreviewCell.y == py && bm.PreviewCanBuild
                    && bm.PreviewFootprint == R56Storefront.Footprint(data, rot);
                if (prev) { prev = bm.ExternalConfirmPlacement(true); yield return WaitReal(0.12f); }
                ER3Building nb = null;
                foreach (ER3Building b in e.buildings) if (b.bid == tag && b.x == px && b.y == py) { nb = b; break; }
                bool ok = prev && nb != null && nb.w == (swap && rot == 1 ? data.height : data.width) && nb.h == (swap && rot == 1 ? data.width : data.height)
                    && nb.rot == (rot & 1) && Math.Abs(nb.paid - cfg.byId[tag].cost) < 1e-9 && FindDec(tag, px, py, grid) != null;
                if (ok) { placed31++; placedRows.Add(new Dictionary<string, object> { ["id"] = tag, ["uid"] = nb.uid, ["x"] = px, ["y"] = py }); }
                else { placedBad++; Check("r61f place all " + tag, false, "prev=" + prev + " px=" + px + "," + py + " state=" + (nb != null ? nb.state : -1)); }
                if (ui.placement.CurrentMode != R5PlacementUi.Mode.None) { yield return R61FormalCancel(); }
            }
            Check("r61f all 32 formal placed", placed31 == 31 && placedBad == 0, "ok=" + placed31 + " bad=" + placedBad + " total=" + e.buildings.Count);
            Check("r61f no tower / not combat", e.DefenseSummary()["defense_tower_count"] is int tcnt && tcnt == 1,
                "towers=" + (e.DefenseSummary()["defense_tower_count"] ?? "null"));
            var snap = r3.BuildDay10Snapshot();
            var srows = J.Arr(snap, "buildings");
            int r61Snap = 0, r61Leak = 0;
            if (srows != null)
            {
                foreach (object o in srows)
                {
                    var row = J.Obj(o);
                    string bid = J.Str(row, "bid");
                    if (bid == null || !bid.StartsWith("r61_")) continue;
                    r61Snap++;
                    var def = J.Obj(row, "defense");
                    if (def == null || J.Int(def, "defense_range") != 0 || !J.Bool(def, "legacy_no_tower")
                        || J.Str(def, "integration") != "decorative_not_combat" || !string.IsNullOrEmpty(J.Str(def, "tower_text"))) r61Leak++;
                }
            }
            Check("r61f snapshot defense neutral", r61Snap >= 32 && r61Leak == 0, "rows=" + r61Snap + " leak=" + r61Leak);

            // autotile fence + stone wall: L corner, break, isolated rotated, demolition refresh
            var tileReport = new List<object>();
            foreach (string tag in new[] { "r61_fence_white", "r61_stone_wall" })
            {
                yield return R61FormalSelectCard(tag);
                if (bm.SelectedBuilding == null || bm.SelectedBuilding.name != tag) { Check("r61f tile select " + tag, false); continue; }
                int[][] offsets = { new[] { 0, 0 }, new[] { 1, 0 }, new[] { 2, 0 }, new[] { 2, 1 }, new[] { 6, 0 } };
                int sx, sy;
                if (!R61FormalFindSeed(tag, offsets, out sx, out sy)) { Check("r61f tile seed " + tag, false); yield return R61FormalCancel(); continue; }
                var cells = new List<Vector2Int>();
                int bad = 0;
                for (int i = 0; i < offsets.Length; i++)
                {
                    int x = sx + offsets[i][0], y = sy + offsets[i][1];
                    Vector2 sp = CellPx(x, y);
                    bm.ExternalSetPreviewAt(sp);
                    yield return WaitReal(0.12f);
                    if (i == offsets.Length - 1)
                    {
                        Vector2 rc;
                        if (ui.placement.TryGetChipCenterSafe("rotate", out rc)) { ClickSafe("r61f-tile-rotate", rc); yield return WaitReal(0.25f); }
                        bm.ExternalSetPreviewAt(sp);
                        yield return WaitReal(0.15f);
                    }
                    bool ok = bm.HasPreview && bm.PreviewCell.x == x && bm.PreviewCell.y == y && bm.PreviewCanBuild
                        && bm.ExternalConfirmPlacement(true);
                    yield return WaitReal(0.1f);
                    if (!ok) { bad++; Check("r61f tile place " + tag + " " + x + "," + y, false, "reason=" + bm.PreviewDenyReason + " cell=" + bm.PreviewCell); }
                    else cells.Add(new Vector2Int(x, y));
                }
                if (ui.placement.CurrentMode != R5PlacementUi.Mode.None) { yield return R61FormalCancel(); }
                yield return WaitReal(0.5f);
                int maskBad = 0;
                for (int i = 0; i < cells.Count; i++)
                {
                    Vector2Int c = cells[i];
                    int r = i == cells.Count - 1 ? 1 : 0;
                    R61Decoration dec = FindDec(tag, c.x, c.y, grid);
                    SpriteRenderer sr = dec != null ? dec.GetComponent<SpriteRenderer>() : null;
                    string got = sr != null && sr.sprite != null ? sr.sprite.name : "";
                    string want = R61ExpectedSprite(tag, c.x, c.y, r, grid);
                    int mask = R61ExpectedMask(tag, c.x, c.y, grid);
                    if (got != want) maskBad++;
                    placedRows.Add(new Dictionary<string, object> { ["id"] = tag, ["x"] = c.x, ["y"] = c.y, ["rot"] = r, ["mask"] = mask });
                }
                Check("r61f " + tag + " L/corner/isolated masks", bad == 0 && maskBad == 0 && cells.Count == offsets.Length,
                    "placed=" + cells.Count + " bad=" + bad + " maskBad=" + maskBad);
                // break the run: remove middle cell (sx+1,sy)
                R61Decoration mid = FindDec(tag, sx + 1, sy, grid);
                bool removed = mid != null && bm.ExternalDemolishBuilding(mid.GetComponent<BuildingInstance>());
                yield return WaitReal(0.5f);
                R61Decoration dl = FindDec(tag, sx, sy, grid);
                R61Decoration dr = FindDec(tag, sx + 2, sy, grid);
                R61Decoration dcor = FindDec(tag, sx + 2, sy + 1, grid);
                string lg = dl != null && dl.GetComponent<SpriteRenderer>().sprite != null ? dl.GetComponent<SpriteRenderer>().sprite.name : "";
                string rg = dr != null && dr.GetComponent<SpriteRenderer>().sprite != null ? dr.GetComponent<SpriteRenderer>().sprite.name : "";
                string cg = dcor != null && dcor.GetComponent<SpriteRenderer>().sprite != null ? dcor.GetComponent<SpriteRenderer>().sprite.name : "";
                GridObject gone = grid.GetGridObject(sx + 1, sy);
                bool occGone = e.occ[sy * e.w + sx + 1] < 0;
                Check("r61f " + tag + " middle removed refresh",
                    removed && FindDec(tag, sx + 1, sy, grid) == null && gone.GetPlacedObject() == null && occGone
                    && lg == R61ExpectedSprite(tag, sx, sy, 0, grid) && rg == R61ExpectedSprite(tag, sx + 2, sy, 0, grid)
                    && cg == R61ExpectedSprite(tag, sx + 2, sy + 1, 0, grid),
                    "left=" + lg + " right=" + rg + " corner=" + cg + " occGone=" + occGone);
                tileReport.Add(new Dictionary<string, object> { ["tag"] = tag, ["sx"] = sx, ["sy"] = sy, ["cells"] = cells.Count, ["maskBad"] = maskBad, ["removed"] = removed });
                placedRows.Add(new Dictionary<string, object> { ["id"] = tag, ["removedAt"] = new[] { sx + 1, sy }, ["seed"] = new[] { sx, sy } });
            }
            yield return WaitReal(0.3f);

            // save and record expect for restart verification
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3.engine;
            int savedDay = gm != null ? gm.day : 6;
            gm.SaveGameState();
            yield return null;
            Dictionary<string, object> engState;
            var savedRows = R6SavedRows(out engState);
            var expectRows = new List<object>();
            var placedSave = bm.GetPlacedBuildingsSaveData();
            int saveRotBad = 0, saveRowsCount = 0;
            foreach (ER3Building b in e.buildings)
            {
                if (b.bid == null || !b.bid.StartsWith("r61_")) continue;
                saveRowsCount++;
                Dictionary<string, object> sr = null;
                if (savedRows != null) savedRows.TryGetValue(b.uid.ToString(), out sr);
                int storeRot = b.rot;
                BuildingInstance inst = r3.InstanceForUid(b.uid);
                R56Storefront store = inst != null ? inst.GetComponent<R56Storefront>() : null;
                if (store != null) storeRot = store.State;
                BuildingSaveData pb = placedSave.Find(x => x != null && x.buildingName == b.bid && x.gridX == b.x && x.gridY == b.y);
                if (sr == null || !sr.ContainsKey("rot") || J.Int(sr, "rot") != b.rot || pb == null || pb.rotation != storeRot) saveRotBad++;
                expectRows.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["id"] = b.bid, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                    ["rot"] = b.rot, ["storeRot"] = storeRot, ["paid"] = b.paid,
                });
            }
            Check("r61f save rot rows", saveRowsCount >= 32 && saveRotBad == 0 && savedRows != null,
                "count=" + saveRowsCount + " bad=" + saveRotBad + " savedRows=" + (savedRows != null ? savedRows.Count : -1));
            string savePath = SaveManager.GetSaveFilePath();
            string saveText = File.Exists(savePath) ? File.ReadAllText(savePath) : "";
            Check("r61f save contains decorations", saveText.Contains("r61_") && saveText.Contains("rot"), "len=" + saveText.Length);
            var expect = new Dictionary<string, object>
            {
                ["schema"] = "r61-formal-expect-1", ["day"] = savedDay, ["rows"] = expectRows,
                ["tiles"] = tileReport, ["placedTotal"] = saveRowsCount,
            };
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(savePath), R61FormalExpectFile), ER3Json.Write(expect, false), Encoding.UTF8);
            R6Write("r61_formal_report.json", expect);
            yield return ShotWin("r61_formal_town.png");
            yield return WaitReal(0.2f);
        }

        private IEnumerator R61FormalCancel()
        {
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.None) { ui.CancelPlacement(); yield return WaitReal(0.25f); }
            if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.2f); }
        }

        private IEnumerator RunR61FormalReload()
        {
            Check("r61fr isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            string expectPath = Path.Combine(Path.GetDirectoryName(SaveManager.GetSaveFilePath()), R61FormalExpectFile);
            Dictionary<string, object> expect = null;
            if (File.Exists(expectPath)) { try { expect = J.Obj(ER3Json.Parse(File.ReadAllText(expectPath))); } catch { } }
            Check("r61fr expect file", expect != null);
            if (expect == null) yield break;
            yield return R6ContinueFromMenu();
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r61fr runtime", false); yield break; }
            if (cam == null) cam = Camera.main;
            if (ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.5f); }
            yield return WaitReal(0.5f);
            ER3Engine e = r3.engine;
            GridSystem grid = ui.bm.GetGrid();
            int wantDay = J.Int(expect, "day", 6);
            Check("r61fr day restored", gm.day == wantDay && e.day == wantDay, "gm=" + gm.day + " eng=" + e.day + " want=" + wantDay);
            var rows = J.Arr(expect, "rows");
            int checkedRows = 0, badRows = 0;
            ER3Building moveTargetB = null;
            foreach (object o in rows)
            {
                var r = J.Obj(o);
                string id = J.Str(r, "id");
                int uid = J.Int(r, "uid");
                if (uid <= 0) continue;
                int x = J.Int(r, "x"), y = J.Int(r, "y"), w = J.Int(r, "w"), h = J.Int(r, "h"), rot = J.Int(r, "rot"), storeRot = J.Int(r, "storeRot");
                checkedRows++;
                ER3Building b;
                bool has = e.by_uid.TryGetValue(uid, out b);
                R61Decoration dec = FindDec(id, x, y, grid);
                bool ok = has && b.bid == id && b.x == x && b.y == y && b.w == w && b.h == h && b.rot == rot && dec != null;
                if (ok)
                {
                    SpriteRenderer sr = dec.GetComponent<SpriteRenderer>();
                    string got = sr != null && sr.sprite != null ? sr.sprite.name : "";
                    string wantSpr = R61ExpectedSprite(id, x, y, storeRot, grid);
                    R56Storefront st = dec.GetComponent<R56Storefront>();
                    bool stOk = st == null || st.State == storeRot;
                    if (got != wantSpr || !stOk) { ok = false; }
                }
                if (!ok) badRows++;
                if (moveTargetB == null && id == "r61_rose_arch" && has) moveTargetB = b;
            }
            Check("r61fr all decorations restored", rows != null && checkedRows >= 32 && badRows == 0 && checkedRows == J.Int(expect, "placedTotal"),
                "checked=" + checkedRows + " bad=" + badRows + " want=" + J.Int(expect, "placedTotal"));
            var tiles = J.Arr(expect, "tiles");
            int tileOk = 0, tileBad = 0;
            if (tiles != null)
            {
                foreach (object o in tiles)
                {
                    var t = J.Obj(o);
                    string tag = J.Str(t, "tag");
                    int sx = J.Int(t, "sx"), sy = J.Int(t, "sy");
                    R61Decoration mid = FindDec(tag, sx + 1, sy, grid);
                    R61Decoration l = FindDec(tag, sx, sy, grid);
                    R61Decoration r = FindDec(tag, sx + 2, sy, grid);
                    R61Decoration c = FindDec(tag, sx + 2, sy + 1, grid);
                    bool ok = mid == null && l != null && r != null && c != null
                        && R61FormalSpriteName(l) == R61ExpectedSprite(tag, sx, sy, 0, grid)
                        && R61FormalSpriteName(r) == R61ExpectedSprite(tag, sx + 2, sy, 0, grid)
                        && R61FormalSpriteName(c) == R61ExpectedSprite(tag, sx + 2, sy + 1, 0, grid);
                    if (ok) tileOk++; else tileBad++;
                }
            }
            Check("r61fr tiles/break restored", tiles != null && tileBad == 0 && tileOk == tiles.Count, "ok=" + tileOk + " bad=" + tileBad);

            // move cancel + commit on rotated rectangular decoration
            if (moveTargetB != null)
            {
                BuildingInstance inst = r3.InstanceForUid(moveTargetB.uid);
                int ox = moveTargetB.x, oy = moveTargetB.y;
                int rot = moveTargetB.rot;
                int tx = -1, ty = -1;
                Vector2Int mfp = R56Storefront.Footprint(R5Data.DataFor("r61_rose_arch", false), rot);
                for (int rr = 1; rr <= 12 && tx < 0; rr++)
                    for (int dy = -rr; dy <= rr && tx < 0; dy++)
                        for (int dx = -rr; dx <= rr; dx++)
                        {
                            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != rr) continue;
                            int x = ox + dx, y = oy + dy;
                            if (!grid.CanBuildArea(x, y, mfp.x, mfp.y)) continue;
                            if (!e.CanPlace("r61_rose_arch", x, y, moveTargetB.uid, rot)) continue;
                            Vector2 sp = CellPx(x, y);
                            if (sp.x < Screen.width * 0.12f || sp.x > Screen.width * 0.88f || sp.y < Screen.height * 0.22f || sp.y > Screen.height * 0.78f) continue;
                            tx = x; ty = y; break;
                        }
                Check("r61fr move target " + tx + "," + ty, inst != null && tx >= 0);
                if (inst != null && tx >= 0)
                {
                    ui.bm.EnterMoveMode();
                    yield return WaitReal(0.35f);
                    Vector2 op = CellPx(ox, oy);
                    bool began = ui.bm.ExternalBeginCarry(inst, op);
                    yield return WaitReal(0.15f);
                    ui.bm.ExternalUpdateCarry(CellPx(tx, ty));
                    yield return WaitReal(0.3f);
                    string mlabel = ui.placement.LabelText ?? "";
                    Check("r61fr carry rotated footprint/label", began && ui.bm.CarriedFootprint == R56Storefront.Footprint(inst.GetBuildingData(), rot)
                        && mlabel.Contains(ui.bm.CarriedFootprint.x + "×" + ui.bm.CarriedFootprint.y),
                        "fp=" + ui.bm.CarriedFootprint + " label=" + mlabel + " can=" + ui.bm.PreviewCanBuild);
                    ui.bm.ExternalCancelCarry();
                    yield return WaitReal(0.3f);
                    ER3Building afterCancel;
                    e.by_uid.TryGetValue(moveTargetB.uid, out afterCancel);
                    Check("r61fr move cancel keeps origin", afterCancel != null && afterCancel.x == ox && afterCancel.y == oy
                        && FindDec("r61_rose_arch", ox, oy, grid) != null, "after=" + (afterCancel != null ? afterCancel.x + "," + afterCancel.y : "missing"));
                    ui.bm.EnterMoveMode();
                    yield return WaitReal(0.3f);
                    Vector2 op2 = CellPx(ox, oy);
                    ui.bm.ExternalBeginCarry(inst, op2);
                    yield return WaitReal(0.15f);
                    ui.bm.ExternalUpdateCarry(CellPx(tx, ty));
                    yield return WaitReal(0.3f);
                    bool moved = ui.bm.PreviewCanBuild && ui.bm.ExternalCommitCarry();
                    yield return WaitReal(0.4f);
                    ER3Building movedB;
                    e.by_uid.TryGetValue(moveTargetB.uid, out movedB);
                    bool occOk = movedB != null && e.occ[ty * e.w + tx] == movedB.uid && e.occ[(ty + 1) * e.w + tx] == movedB.uid && e.occ[ty * e.w + tx + 1] != movedB.uid;
                    Check("r61fr move commit rotated", moved && movedB != null && movedB.x == tx && movedB.y == ty
                        && movedB.w == mfp.x && movedB.h == mfp.y && movedB.rot == rot && occOk
                        && FindDec("r61_rose_arch", tx, ty, grid) != null && FindDec("r61_rose_arch", ox, oy, grid) == null,
                        "at=" + (movedB != null ? movedB.x + "," + movedB.y + " w=" + movedB.w + " h=" + movedB.h : "missing"));
                }
            }

            // demolish one formal decoration and verify save/reload state
            ER3Building demB = null;
            foreach (ER3Building b in e.buildings)
                if (b.bid == "r61_hydrangea_bush") { demB = b; break; }
            if (demB != null)
            {
                BuildingInstance di = r3.InstanceForUid(demB.uid);
                int dx = demB.x, dy = demB.y;
                bool dem = di != null && ui.bm.ExternalDemolishBuilding(di);
                yield return WaitReal(0.4f);
                Check("r61fr demolish formal", dem && !e.by_uid.ContainsKey(demB.uid)
                    && FindDec("r61_hydrangea_bush", dx, dy, grid) == null && e.occ[dy * e.w + dx] < 0,
                    "dem=" + dem + " at=" + dx + "," + dy);
            }
            yield return ShotWin("r61_formal_reload.png");
            yield return WaitReal(0.2f);
        }

        private static string R61FormalSpriteName(R61Decoration d)
        {
            SpriteRenderer sr = d != null ? d.GetComponent<SpriteRenderer>() : null;
            return sr != null && sr.sprite != null ? sr.sprite.name : "";
        }
    }
}
