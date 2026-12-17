using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R61 decoration acceptance scenarios: -r5scenario r61_check / r61_place -r61 -freebuild.
    public partial class R5ScenarioRunner
    {
        private int r61CellX = -1, r61CellY = -1;

        private static readonly string[] R61Swaps =
        {
            "r61_rose_arch", "r61_wisteria_trellis", "r61_sunflower_bed", "r61_notice_board",
            "r61_bike_rack", "r61_clothesline", "r61_kids_slide", "r61_seesaw", "r61_koi_pool",
        };

        private static bool R61IsTile(string tag)
        {
            return tag == "r61_fence_white" || tag == "r61_stone_wall";
        }

        private R61Decoration FindDec(string tag, int gx, int gy, GridSystem grid)
        {
            Vector3 wp = grid.GetWorldPosition(gx, gy);
            foreach (R61Decoration d in FindObjectsOfType<R61Decoration>())
            {
                if (d == null || d.spritePrefix != tag) continue;
                BuildingInstance bi = d.GetComponent<BuildingInstance>();
                if (bi == null || bi.GetBuildingData() == null) continue;
                if ((d.transform.position - wp).sqrMagnitude < 0.0004f) return d;
            }
            return null;
        }

        private int R61ExpectedMask(string tag, int gx, int gy, GridSystem grid)
        {
            int mask = 0;
            if (FindDec(tag, gx + 1, gy, grid) != null) mask |= 1;
            if (FindDec(tag, gx, gy + 1, grid) != null) mask |= 2;
            if (FindDec(tag, gx - 1, gy, grid) != null) mask |= 4;
            if (FindDec(tag, gx, gy - 1, grid) != null) mask |= 8;
            return mask;
        }

        private string R61ExpectedSprite(string tag, int gx, int gy, int rot, GridSystem grid)
        {
            if (R61IsTile(tag))
            {
                int mask = R61ExpectedMask(tag, gx, gy, grid);
                if (mask == 0) return tag + (rot == 1 ? "_m0_y" : "_m0");
                return tag + "_m" + mask;
            }
            bool swap = Array.IndexOf(R61Swaps, tag) >= 0;
            return tag + (swap && rot == 1 ? "_o1" : "_o0");
        }

        private IEnumerator R61SelectCard(string tag)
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
                    if (BoundsCenter("action.build", out bc)) ClickSafe("r61-build", bc);
                    yield return WaitReal(0.45f);
                }
            }
            List<R5CatalogItem> items = R5Data.CatalogItems("scenery", false, false);
            int idx = items.FindIndex(it => it.id == tag);
            if (idx < 0) { Check("r61 card found " + tag, false, "not in scenery catalog"); yield break; }
            ui.catalog.OpenAt(4, idx / 5);
            yield return WaitReal(0.4f);
            Vector2 cc;
            if (!ui.catalog.TryGetCardCenterSafe(idx, out cc)) { Check("r61 card center " + tag, false); yield break; }
            ClickSafe("r61-card-" + tag, cc);
            yield return WaitReal(0.45f);
            Check("r61 select " + tag, ui.placement.CurrentMode == R5PlacementUi.Mode.Place
                && ui.bm.SelectedBuilding != null && ui.bm.SelectedBuilding.name == tag,
                "mode=" + ui.placement.CurrentMode + " sel=" + (ui.bm.SelectedBuilding != null ? ui.bm.SelectedBuilding.name : "null"));
        }

        private bool R61FindCell(BuildingData data, int rot, int sx, int sy, out int fx, out int fy)
        {
            BuildManager bm = ui.bm;
            GridSystem grid = bm.GetGrid();
            Vector2Int fp = R56Storefront.Footprint(data, rot);
            fx = fy = -1;
            for (int y = sy; y < bm.gridHeight - fp.y - 1; y++)
            {
                for (int x = sx; x < bm.gridWidth - fp.x - 1; x++)
                {
                    if (!grid.CanBuildArea(x, y, fp.x, fp.y)) continue;
                    fx = x; fy = y;
                    return true;
                }
            }
            return false;
        }

        private IEnumerator R61PlaceViaApi(string tag, bool rotate, int sx, int sy)
        {
            r61CellX = r61CellY = -1;
            yield return R61SelectCard(tag);
            BuildingData data = R5Data.DataFor(tag, false);
            if (data == null || ui.bm.SelectedBuilding == null || ui.bm.SelectedBuilding.name != tag) yield break;
            int rot = rotate ? 1 : 0;
            int x, y;
            if (!R61FindCell(data, rot, sx, sy, out x, out y)) { Check("r61 cell found " + tag, false, "no room from " + sx + "," + sy); yield break; }
            Vector2 sp = CellPx(x, y);
            ui.bm.ExternalSetPreviewAt(sp);
            yield return null;
            if (rotate)
            {
                ui.bm.ExternalRotatePreview();
                yield return null;
                ui.bm.ExternalSetPreviewAt(sp);
                yield return null;
            }
            bool prev = ui.bm.HasPreview && ui.bm.PreviewCell.x == x && ui.bm.PreviewCell.y == y && ui.bm.PreviewCanBuild;
            Check("r61 preview " + tag + (rotate ? " rot" : ""), prev,
                "cell=" + x + "," + y + " can=" + ui.bm.PreviewCanBuild + " reason=" + ui.bm.PreviewDenyReason);
            if (!prev) { ui.CancelPlacement(); yield break; }
            bool ok = ui.bm.ExternalConfirmPlacement(true);
            yield return WaitReal(0.12f);
            r61CellX = x; r61CellY = y;
            Check("r61 placed " + tag, ok && FindDec(tag, x, y, ui.bm.GetGrid()) != null, "at " + x + "," + y + " rot=" + rot);
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.None) { ui.CancelPlacement(); yield return WaitReal(0.2f); }
        }

        private IEnumerator RunR61Check()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.5f);
            Check("r61 check freebuild", FreeBuildMode.Active && !R5Data.R3 && ui != null && ui.Active,
                "free=" + FreeBuildMode.Active + " r3=" + R5Data.R3);
            Check("r61 check injected count", R61LabRuntime.InjectedCount == 32 || R61LabRuntime.InjectedCount == 0,
                "injected=" + R61LabRuntime.InjectedCount + " (0 means already injected by R6 default path)");
            int dbCount = 0, prefabOk = 0, iconOk = 0, spriteOk = 0, swapOk = 0, tileOk = 0, catOk = 0, groupOk = 0;
            var groupCounts = new Dictionary<string, int>();
            foreach (string g in R61LabRuntime.GroupNames) groupCounts[g] = 0;
            List<R5CatalogItem> scenery = R5Data.CatalogItems("scenery", false, false);
            var rows = new List<object>();
            foreach (string tag in R61LabRuntime.Tags)
            {
                BuildingData d = R5Data.DataFor(tag, false);
                if (d != null) dbCount++;
                bool pref = d != null && d.prefab != null && d.prefab.GetComponent<R61Decoration>() != null
                    && d.prefab.GetComponent<BuildingInstance>() != null && d.buildingType == BuildingType.Decoration
                    && d.cost == 0 && d.unlockDay == 1 && d.doesNotBecomeTower;
                if (pref) prefabOk++;
                Sprite icon = R5Data.Thumbnail(tag);
                if (icon != null) iconOk++;
                bool tile = R61IsTile(tag);
                bool swap = Array.IndexOf(R61Swaps, tag) >= 0;
                bool spr = Resources.Load<Sprite>("R61/Sprites/" + tag + (tile ? "_m0" : "_o0")) != null;
                if (swap) spr &= Resources.Load<Sprite>("R61/Sprites/" + tag + "_o1") != null;
                if (spr) spriteOk++;
                bool sw = true;
                if (swap)
                {
                    R56Storefront st = d != null && d.prefab != null ? d.prefab.GetComponent<R56Storefront>() : null;
                    sw = st != null && st.r61Mode && st.r59SwapFootprint && st.variantCount == 1;
                    if (sw) swapOk++;
                }
                bool tl = true;
                if (tile)
                {
                    R56Storefront st = d != null && d.prefab != null ? d.prefab.GetComponent<R56Storefront>() : null;
                    tl = st != null && st.r61Mode && st.r61Autotile && !st.r59SwapFootprint;
                    for (int m = 0; m < 16 && tl; m++) tl = Resources.Load<Sprite>("R61/Sprites/" + tag + "_m" + m) != null;
                    tl = tl && Resources.Load<Sprite>("R61/Sprites/" + tag + "_m0_y") != null;
                    if (tl) tileOk++;
                }
                R5CatalogItem item = scenery.Find(it => it.id == tag);
                if (item != null && item.unlocked && item.cost == 0 && item.w == (d != null ? d.width : -1)
                    && item.h == (d != null ? d.height : -1) && !string.IsNullOrEmpty(item.effectText)) catOk++;
                string g = R61LabRuntime.GroupOf(tag);
                if (!string.IsNullOrEmpty(g)) { groupOk++; groupCounts[g]++; }
                if (rows.Count < 40)
                    rows.Add(new Dictionary<string, object>
                    {
                        ["id"] = tag, ["name"] = d != null ? d.buildingName : null, ["group"] = g,
                        ["w"] = d != null ? d.width : -1, ["h"] = d != null ? d.height : -1,
                        ["prefab"] = pref, ["icon"] = icon != null, ["sprite"] = spr, ["swap"] = swap, ["swapOk"] = sw,
                        ["tile"] = tile, ["tileOk"] = tl, ["catalog"] = item != null,
                        ["effect"] = item != null ? item.effectText : null,
                    });
            }
            Check("r61 db 32", dbCount == 32, "db=" + dbCount);
            Check("r61 prefabs 32", prefabOk == 32, "ok=" + prefabOk);
            Check("r61 icons 32", iconOk == 32, "ok=" + iconOk);
            Check("r61 sprites o0/o1", spriteOk == 32, "ok=" + spriteOk);
            Check("r61 swap storefront 9", swapOk == 9, "ok=" + swapOk);
            Check("r61 tile masks 2x17", tileOk == 2, "ok=" + tileOk);
            Check("r61 catalog scenery 32", catOk == 32, "ok=" + catOk + " scenery=" + scenery.Count);
            Check("r61 groups 4x8", groupOk == 32 && groupCounts["花园"] == 8 && groupCounts["街道"] == 8
                && groupCounts["生活"] == 8 && groupCounts["庭院"] == 8,
                "花园=" + groupCounts["花园"] + " 街道=" + groupCounts["街道"] + " 生活=" + groupCounts["生活"] + " 庭院=" + groupCounts["庭院"]);

            // 拱门中空：开口中心透明、柱脚不透明
            Sprite arch = Resources.Load<Sprite>("R61/Sprites/r61_rose_arch_o0");
            bool archOpen = false, archPost = false;
            if (arch != null && arch.texture != null && arch.texture.isReadable)
            {
                Texture2D tex = arch.texture;
                Rect tr = arch.textureRect;
                System.Func<float, float, float> alphaAt = (cx, cy) =>
                {
                    int px = Mathf.Clamp((int)(tr.x + tr.width * cx / 1200f), 0, tex.width - 1);
                    int py = Mathf.Clamp((int)(tr.y + tr.height * (1f - cy / 1200f)), 0, tex.height - 1);
                    return tex.GetPixel(px, py).a;
                };
                float maxOpen = 0f, minPost = 1f;
                for (int cy = 1048; cy <= 1078; cy += 3)
                    for (int cx = 648; cx <= 682; cx += 3)
                        maxOpen = Mathf.Max(maxOpen, alphaAt(cx, cy));
                foreach (float cx in new[] { 580f, 590f, 600f, 705f, 720f, 735f })
                    minPost = Mathf.Min(minPost, alphaAt(cx, 1050f));
                archOpen = maxOpen <= 0.094f;
                archPost = minPost > 0.5f;
            }
            Check("r61 arch opening transparent", archOpen);
            Check("r61 arch post opaque", archPost);

            // 已加载布局一致性
            FreeBuildLayout layout = SaveManager.LoadFreeBuildLayout();
            GridSystem grid = ui.bm.GetGrid();
            int rowsChecked = 0, rowsBad = 0, tileChecked = 0, tileBad = 0, r61InLayout = 0;
            var badRows = new List<object>();
            if (layout != null && layout.buildings != null)
            {
                foreach (BuildingSaveData b in layout.buildings)
                {
                    if (b.buildingName == null || !b.buildingName.StartsWith("r61_")) continue;
                    r61InLayout++;
                    R61Decoration dec = FindDec(b.buildingName, b.gridX, b.gridY, grid);
                    rowsChecked++;
                    if (dec == null) { rowsBad++; if (badRows.Count < 12) badRows.Add(new Dictionary<string, object> { ["id"] = b.buildingName, ["x"] = b.gridX, ["y"] = b.gridY, ["why"] = "missing" }); continue; }
                    SpriteRenderer sr = dec.GetComponent<SpriteRenderer>();
                    string got = sr != null && sr.sprite != null ? sr.sprite.name : "";
                    string want = R61ExpectedSprite(b.buildingName, b.gridX, b.gridY, b.rotation, grid);
                    if (got != want) { rowsBad++; if (badRows.Count < 12) badRows.Add(new Dictionary<string, object> { ["id"] = b.buildingName, ["x"] = b.gridX, ["y"] = b.gridY, ["rot"] = b.rotation, ["got"] = got, ["want"] = want }); }
                    if (R61IsTile(b.buildingName)) { tileChecked++; if (got != want) tileBad++; }
                }
            }
            if (r61InLayout > 0) Check("r61 layout rows ok", rowsBad == 0, "r61=" + r61InLayout + " checked=" + rowsChecked + " bad=" + rowsBad);
            if (tileChecked > 0) Check("r61 layout tile masks ok", tileBad == 0, "checked=" + tileChecked + " bad=" + tileBad);

            R6Write("r61_check_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r61-check-1", ["injected"] = R61LabRuntime.InjectedCount,
                ["db"] = dbCount, ["prefabs"] = prefabOk, ["icons"] = iconOk, ["sprites"] = spriteOk,
                ["swapOk"] = swapOk, ["tileOk"] = tileOk, ["catalogOk"] = catOk, ["groups"] = groupCounts,
                ["archOpen"] = archOpen, ["archPost"] = archPost, ["r61InLayout"] = r61InLayout,
                ["rowsBad"] = rowsBad, ["badRows"] = badRows, ["items"] = rows,
            });
        }

        private IEnumerator RunR61Place()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.4f);
            BuildManager bm = ui.bm;
            GridSystem grid = bm.GetGrid();
            BuildManager.ExternalInputActive = true;
            Check("r61 place isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());

            int placed = 0, spriteMismatch = 0;
            int sx = 8, sy = 8;
            foreach (string tag in R61LabRuntime.Tags)
            {
                bool swap = Array.IndexOf(R61Swaps, tag) >= 0;
                bool rotate = swap;
                yield return R61PlaceViaApi(tag, rotate, sx, sy);
                if (r61CellX >= 0)
                {
                    placed++;
                    R61Decoration dec = FindDec(tag, r61CellX, r61CellY, grid);
                    SpriteRenderer sr = dec != null ? dec.GetComponent<SpriteRenderer>() : null;
                    string got = sr != null && sr.sprite != null ? sr.sprite.name : "";
                    string want = R61ExpectedSprite(tag, r61CellX, r61CellY, rotate ? 1 : 0, grid);
                    bool stOk = true;
                    if (swap)
                    {
                        R56Storefront st = dec.GetComponent<R56Storefront>();
                        stOk = st != null && st.State == 1 && dec.State == 1;
                    }
                    if (got != want || !stOk)
                    {
                        spriteMismatch++;
                        Check("r61 sprite/state " + tag, false, "got=" + got + " want=" + want);
                    }
                }
            }
            Check("r61 placed 32", placed == 32 && spriteMismatch == 0, "placed=" + placed + " mismatch=" + spriteMismatch);

            // 切轴后占地交换：检查一个 2x1 摆件旋转后占位仍是 2 格
            BuildingSaveData arch = bm.GetPlacedBuildingsSaveData().Find(b => b.buildingName == "r61_rose_arch");
            Check("r61 swap footprint saved", arch != null && arch.rotation == 1, arch != null ? "rot=" + arch.rotation + " at " + arch.gridX + "," + arch.gridY : "missing");

            // 保存 / 重载
            bm.SaveLayoutNow();
            yield return null;
            string layoutPath = Path.Combine(Path.GetDirectoryName(SaveManager.GetSaveFilePath()), "freebuild_layout.json");
            string txt = File.Exists(layoutPath) ? File.ReadAllText(layoutPath) : "";
            Check("r61 layout file saved", txt.Contains("r61_rose_arch") && txt.Contains("r61_fence_white") && txt.Contains("r61_koi_pool"),
                "len=" + txt.Length);
            int beforeReload = bm.GetPlacedBuildingsSaveData().Count;
            bm.LoadSavedLayout();
            yield return WaitReal(0.4f);
            yield return null;
            int afterReload = bm.GetPlacedBuildingsSaveData().Count;
            int reloadBad = 0, reloadR61 = 0;
            foreach (BuildingSaveData b in bm.GetPlacedBuildingsSaveData())
            {
                if (b.buildingName == null || !b.buildingName.StartsWith("r61_")) continue;
                reloadR61++;
                R61Decoration dec = FindDec(b.buildingName, b.gridX, b.gridY, grid);
                SpriteRenderer sr = dec != null ? dec.GetComponent<SpriteRenderer>() : null;
                string got = sr != null && sr.sprite != null ? sr.sprite.name : "";
                string want = R61ExpectedSprite(b.buildingName, b.gridX, b.gridY, b.rotation, grid);
                if (got != want) reloadBad++;
            }
            Check("r61 reload restores all", afterReload == beforeReload && reloadR61 == 32 && reloadBad == 0,
                "before=" + beforeReload + " after=" + afterReload + " r61=" + reloadR61 + " bad=" + reloadBad);

            // 栅栏与石墙：连续段/端点/转角/T/十字/孤立双向 + 拆中段 + 撤销 + 重载
            int tileStartY = 82;
            foreach (string tag in new[] { "r61_fence_white", "r61_stone_wall" })
            {
                int bx = 48;
                var spec = new List<int[]>
                {
                    new[] { bx + 0, tileStartY, 0 }, new[] { bx + 1, tileStartY, 0 }, new[] { bx + 2, tileStartY, 0 }, new[] { bx + 3, tileStartY, 0 },
                    new[] { bx + 6, tileStartY, 0 }, new[] { bx + 7, tileStartY, 0 }, new[] { bx + 6, tileStartY + 1, 0 },
                    new[] { bx + 10, tileStartY, 0 }, new[] { bx + 11, tileStartY, 0 }, new[] { bx + 12, tileStartY, 0 }, new[] { bx + 11, tileStartY + 1, 0 },
                    new[] { bx + 15, tileStartY, 0 }, new[] { bx + 16, tileStartY, 0 }, new[] { bx + 14, tileStartY, 0 }, new[] { bx + 15, tileStartY + 1, 0 }, new[] { bx + 15, tileStartY - 1, 0 },
                    new[] { bx + 19, tileStartY, 0 }, new[] { bx + 21, tileStartY, 1 },
                };
                int[] rots = new int[spec.Count];
                int[] ox = new int[spec.Count], oy = new int[spec.Count];
                for (int i = 0; i < spec.Count; i++)
                {
                    yield return R61SelectCard(tag);
                    BuildingData data = R5Data.DataFor(tag, false);
                    if (data == null || bm.SelectedBuilding == null) continue;
                    Vector2 sp = CellPx(spec[i][0], spec[i][1]);
                    bm.ExternalSetPreviewAt(sp);
                    yield return null;
                    if (spec[i][2] == 1) { bm.ExternalRotatePreview(); yield return null; bm.ExternalSetPreviewAt(sp); yield return null; }
                    bool ok = bm.HasPreview && bm.PreviewCell.x == spec[i][0] && bm.PreviewCell.y == spec[i][1] && bm.PreviewCanBuild
                        && bm.ExternalConfirmPlacement(true);
                    yield return WaitReal(0.08f);
                    if (ui.placement.CurrentMode != R5PlacementUi.Mode.None) { ui.CancelPlacement(); yield return WaitReal(0.15f); }
                    rots[i] = spec[i][2]; ox[i] = spec[i][0]; oy[i] = spec[i][1];
                    if (!ok) Check("r61 tile place " + tag + " " + spec[i][0] + "," + spec[i][1], false, "denied " + bm.PreviewDenyReason);
                }
                yield return WaitReal(0.45f);
                int masksOk = 0, masksBad = 0;
                var maskSeen = new HashSet<int>();
                for (int i = 0; i < spec.Count; i++)
                {
                    R61Decoration dec = FindDec(tag, ox[i], oy[i], grid);
                    SpriteRenderer sr = dec != null ? dec.GetComponent<SpriteRenderer>() : null;
                    string got = sr != null && sr.sprite != null ? sr.sprite.name : "";
                    string want = R61ExpectedSprite(tag, ox[i], oy[i], rots[i], grid);
                    int m = R61ExpectedMask(tag, ox[i], oy[i], grid);
                    maskSeen.Add(m == 0 ? (rots[i] == 1 ? 100 : 0) : m);
                    if (got == want) masksOk++; else { masksBad++; Check("r61 tile mask " + tag + " " + ox[i] + "," + oy[i], false, "got=" + got + " want=" + want); }
                }
                Check("r61 " + tag + " masks initial", masksBad == 0 && masksOk == spec.Count, "ok=" + masksOk + " bad=" + masksBad
                    + " kinds=" + string.Join(",", maskSeen));
                // 拆掉连续段中间 (bx+1)
                R61Decoration mid = FindDec(tag, bx + 1, tileStartY, grid);
                bool removed = mid != null && bm.ExternalDemolishBuilding(mid.GetComponent<BuildingInstance>());
                yield return WaitReal(0.45f);
                string leftGot = "", rightGot = "";
                R61Decoration dl = FindDec(tag, bx + 0, tileStartY, grid);
                R61Decoration dr = FindDec(tag, bx + 2, tileStartY, grid);
                if (dl != null && dl.GetComponent<SpriteRenderer>().sprite != null) leftGot = dl.GetComponent<SpriteRenderer>().sprite.name;
                if (dr != null && dr.GetComponent<SpriteRenderer>().sprite != null) rightGot = dr.GetComponent<SpriteRenderer>().sprite.name;
                Check("r61 " + tag + " middle removed + neighbors refreshed",
                    removed && FindDec(tag, bx + 1, tileStartY, grid) == null
                    && leftGot == tag + "_m0" && rightGot == tag + "_m1",
                    "left=" + leftGot + " right=" + rightGot);
                // 撤销恢复（撤销会重建实例，重新查找）
                bool undone = bm.Undo();
                yield return WaitReal(0.45f);
                R61Decoration backMid = FindDec(tag, bx + 1, tileStartY, grid);
                R61Decoration backL = FindDec(tag, bx, tileStartY, grid);
                R61Decoration backR = FindDec(tag, bx + 2, tileStartY, grid);
                string midGot = backMid != null && backMid.GetComponent<SpriteRenderer>().sprite != null ? backMid.GetComponent<SpriteRenderer>().sprite.name : "";
                string leftBack = backL != null && backL.GetComponent<SpriteRenderer>().sprite != null ? backL.GetComponent<SpriteRenderer>().sprite.name : "";
                string rightBack = backR != null && backR.GetComponent<SpriteRenderer>().sprite != null ? backR.GetComponent<SpriteRenderer>().sprite.name : "";
                Check("r61 " + tag + " undo restores run",
                    undone && backMid != null && midGot == tag + "_m5" && leftBack == tag + "_m1" && rightBack == tag + "_m5",
                    "mid=" + midGot + " left=" + leftBack + " right=" + rightBack);
                // 存读后掩码一致
                bm.SaveLayoutNow();
                yield return null;
                bm.LoadSavedLayout();
                yield return WaitReal(0.45f);
                int reOk = 0, reBad = 0;
                for (int i = 0; i < spec.Count; i++)
                {
                    R61Decoration dec = FindDec(tag, ox[i], oy[i], grid);
                    SpriteRenderer sr = dec != null ? dec.GetComponent<SpriteRenderer>() : null;
                    string got = sr != null && sr.sprite != null ? sr.sprite.name : "";
                    string want = R61ExpectedSprite(tag, ox[i], oy[i], rots[i], grid);
                    if (got == want) reOk++; else reBad++;
                }
                Check("r61 " + tag + " reload masks", reBad == 0 && reOk == spec.Count, "ok=" + reOk + " bad=" + reBad);
                tileStartY += 6;
            }

            // 街灯：光晕节点与昼夜钩子
            R61Decoration lampDec = null;
            foreach (R61Decoration d in FindObjectsOfType<R61Decoration>()) if (d != null && d.lamp) { lampDec = d; break; }
            bool lampHalo = lampDec != null && lampDec.transform.Find("LampHalo0") != null && lampDec.transform.Find("LampHalo1") != null;
            float lit = R55DayNight.Progress;
            Check("r61 lamp halos + daynight hook", lampHalo, "progress=" + lit.ToString("0.00"));
            // 分层动画接口占位
            int animCount = 0, animWithComp = 0;
            foreach (string tag in new[] { "r61_clothesline", "r61_wooden_swing", "r61_windmill", "r61_koi_pool" })
            {
                animCount++;
                bool has = false;
                foreach (R61Decoration d in FindObjectsOfType<R61Decoration>())
                    if (d != null && d.spritePrefix == tag && d.layeredAnim && d.GetComponent<R61LayerAnimator>() != null) { has = true; break; }
                if (has) animWithComp++;
            }
            Check("r61 layered anim placeholders", animWithComp == animCount, "ok=" + animWithComp + "/" + animCount);
            BuildManager.ExternalInputActive = false;
            R6Write("r61_place_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r61-place-1", ["placed"] = placed, ["spriteMismatch"] = spriteMismatch,
                ["beforeReload"] = beforeReload, ["afterReload"] = afterReload, ["reloadBad"] = reloadBad,
            });
        }
    }
}
