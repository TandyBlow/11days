using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R6 formal/free-build acceptance scenarios.
    public partial class R5ScenarioRunner
    {
        private const string SkinExpectFile = "r6_skin_expect.json";
        private int r6LastUid = -1, r6LastPx = -1, r6LastPy = -1;

        private void Check(string name, bool ok, string detail)
        {
            Check(name, ok);
            if (!string.IsNullOrEmpty(detail))
            {
                checks[checks.Count - 1] += " | " + detail;
                Debug.Log("[R6Scenario] " + (ok ? "PASS " : "FAIL ") + name + " | " + detail);
            }
        }

        private void R6Write(string file, Dictionary<string, object> data)
        {
            try { File.WriteAllText(Path.Combine(outDir, file), ER3Json.Write(data, true), Encoding.UTF8); }
            catch (Exception e) { Debug.LogWarning("[R6Scenario] write " + file + " failed: " + e.Message); }
        }

        private IEnumerator R6OpenCatalog()
        {
            for (int i = 0; i < 8 && !ui.catalog.IsOpen; i++)
            {
                Vector2 bc;
                if (BoundsCenter("action.build", out bc)) ClickSafe("r6-build", bc);
                yield return WaitReal(0.5f);
            }
        }

        private IEnumerator RunR6Catalog()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            Check("r6 formal economy active", EconomyR3Mode.Enabled && R5Data.R3 && WatercolorBuildingMap.Formal);
            Check("r6 town visuals active", R6Integration.TownActive && R57RoadStyle.RuntimeActive && R57RoadStyle.Scheme == "C",
                R57RoadStyle.DebugInfo());
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            Check("r6 skin reset clean", R6SkinCatalog.Defs.Length == 32 && r3 != null && r3.engine != null);

            List<object> baseList = EconomyR3Api.BuildableList();
            var baseCounts = new int[6];
            var baseOrder = new List<string>[6];
            for (int i = 0; i < 6; i++) baseOrder[i] = new List<string>();
            var baseById = new Dictionary<string, string>();
            foreach (object o in baseList)
            {
                var d = o as Dictionary<string, object>;
                if (d == null) continue;
                string bid = J.Str(d, "id");
                string cat = J.Str(d, "cat");
                int ci = Array.IndexOf(R5Data.Categories, cat);
                if (ci < 0) continue;
                baseCounts[ci]++;
                baseOrder[ci].Add(bid);
                baseById[bid] = cat;
            }
            var skinDefsByCat = new List<R6SkinCatalog.Def>[6];
            for (int i = 0; i < 6; i++) skinDefsByCat[i] = new List<R6SkinCatalog.Def>();
            foreach (R6SkinCatalog.Def def in R6SkinCatalog.Defs)
            {
                string cat;
                if (!baseById.TryGetValue(def.baseId, out cat)) { Check("r6 skin base in list " + def.id, false); continue; }
                int ci = Array.IndexOf(R5Data.Categories, cat);
                if (ci >= 0) skinDefsByCat[ci].Add(def);
            }
            int totalSkinsOk = 0, totalSkinsBad = 0;
            var skinReport = new List<object>();
            for (int ci = 0; ci < 6; ci++)
            {
                string cat = R5Data.Categories[ci];
                List<R5CatalogItem> items = R5Data.CatalogItems(cat, true, false);
                Check("r6 catalog count " + cat + "=" + items.Count,
                    items.Count == baseCounts[ci] + skinDefsByCat[ci].Count,
                    "base=" + baseCounts[ci] + " skins=" + skinDefsByCat[ci].Count + " total=" + items.Count);
                bool baseOrderOk = true;
                int seenSkin = 0;
                for (int i = 0; i < items.Count; i++)
                {
                    if (i < baseCounts[ci])
                    {
                        if (items[i].id != baseOrder[ci][i]) baseOrderOk = false;
                    }
                    else
                    {
                        seenSkin++;
                        if (R6SkinCatalog.TryBaseId(items[i].id, out string unused) == false) baseOrderOk = false;
                    }
                }
                Check("r6 catalog base order preserved " + cat, baseOrderOk, "base=" + baseCounts[ci] + " skinTail=" + seenSkin);
                List<R5CatalogItem> ngItems = R5Data.CatalogItems(cat, true, true);
                var ngById = new Dictionary<string, R5CatalogItem>();
                foreach (R5CatalogItem it in ngItems) ngById[it.id] = it;
                foreach (R6SkinCatalog.Def def in skinDefsByCat[ci])
                {
                    BuildingData data = R5Data.DataFor(def.id, false);
                    BuildingData baseData = R5Data.DataFor(def.baseId, false);
                    BuildingData trueData = R5Data.DataFor(def.id, true);
                    Sprite thumb = R5Data.Thumbnail(def.id);
                    Sprite o0 = Resources.Load<Sprite>((def.id.StartsWith("r59_") ? "R59" : "R60") + "/Sprites/" + def.id + "_o0");
                    Sprite o1 = Resources.Load<Sprite>((def.id.StartsWith("r59_") ? "R59" : "R60") + "/Sprites/" + def.id + "_o1");
                    bool stall = def.id == "r60_fish_stall" || def.id == "r60_flower_cart" || def.id == "r60_lemonade_cart" || def.id == "r60_vegetable_stall";
                    Sprite np0 = stall ? Resources.Load<Sprite>("R60/Sprites/" + def.id + "_o0_np") : null;
                    Sprite np1 = stall ? Resources.Load<Sprite>("R60/Sprites/" + def.id + "_o1_np") : null;
                    R5CatalogItem catItem = null, baseItem = null;
                    foreach (R5CatalogItem it in items)
                    {
                        if (it.id == def.id) catItem = it;
                        if (it.id == def.baseId) baseItem = it;
                    }
                    R5CatalogItem ngItem;
                    ngById.TryGetValue(def.id, out ngItem);
                    R5CatalogItem baseNg;
                    ngById.TryGetValue(def.baseId, out baseNg);
                    ER3Config r6cfg = EconomyR3Mode.Config;
                    ER3BuildingDef bdef = r6cfg != null && r6cfg.byId.ContainsKey(def.baseId) ? r6cfg.byId[def.baseId] : null;
                    double? trueCost = bdef != null ? (double?)Math.Floor(bdef.cost * r6cfg.rules.ng_mult + 0.5) : null;
                    bool prefabOk = data != null && data.prefab != null && data.prefab.GetComponent<BuildingInstance>() != null
                        && (data.prefab.GetComponent<R56Storefront>() != null || data.prefab.GetComponent<R55Orientable>() != null);
                    bool orientOk = true;
                    string display = data != null ? data.buildingName : "";
                    bool aBase = data != null && baseData != null && trueData != null;
                    bool aAssets = prefabOk && thumb != null && o0 != null && o1 != null && (!stall || (np0 != null && np1 != null));
                    bool aName = data != null && !string.IsNullOrEmpty(display) && display.IndexOf('×') < 0
                        && R6SkinCatalog.IsSkin(data.name) && r3.BaseId(data) == def.baseId && R5Data.UnlockName(def.id) == display;
                    bool aGeo = data != null && baseData != null && data.width == baseData.width && data.height == baseData.height
                        && data.cost == baseData.cost && data.unlockDay == baseData.unlockDay;
                    bool aTrue = data != null && trueData != null && trueData.isTrueVersion
                        && trueData.name == def.id + UnlockManager.TrueVersionSuffix
                        && r3.BaseId(trueData) == def.baseId && trueData.prefab == data.prefab
                        && trueCost.HasValue && trueData.cost == (int)Math.Floor(trueCost.Value + 0.5)
                        && baseData != null && trueData.towerRole == (baseData.buildingType == BuildingType.Residential ? TowerRole.Protect : TowerRole.Support);
                    bool aCat = catItem != null && baseItem != null && catItem.unlocked == baseItem.unlocked
                        && catItem.cost == baseItem.cost && catItem.cost == (data != null ? data.cost : -1)
                        && catItem.unlockDay == baseItem.unlockDay && catItem.w == (data != null ? data.width : -1)
                        && catItem.h == (data != null ? data.height : -1);
                    bool aNg = ngItem != null && baseNg != null && ngItem.hasTrue == baseNg.hasTrue
                        && (!ngItem.hasTrue || (trueCost.HasValue && ngItem.costTrue == (int)Math.Floor(trueCost.Value + 0.5)));
                    bool ok = aBase && aAssets && aName && aGeo && aTrue && aCat && aNg && orientOk;
                    if (ok) totalSkinsOk++; else totalSkinsBad++;
                    if (skinReport.Count < 40)
                        skinReport.Add(new Dictionary<string, object>
                        {
                            ["id"] = def.id, ["base"] = def.baseId, ["name"] = display,
                            ["w"] = data != null ? data.width : -1, ["h"] = data != null ? data.height : -1,
                            ["cost"] = data != null ? data.cost : -1, ["trueCost"] = trueData != null ? trueData.cost : -1,
                            ["prefab"] = prefabOk, ["thumb"] = thumb != null, ["o0"] = o0 != null, ["o1"] = o1 != null,
                            ["stallNp"] = !stall || (np0 != null && np1 != null),
                            ["ok"] = ok,
                            ["why"] = (!aBase ? "base;" : "") + (!aAssets ? "assets;" : "") + (!aName ? "name;" : "")
                                + (!aGeo ? "geo;" : "") + (!aTrue ? "true;" : "") + (!aCat ? "cat;" : "") + (!aNg ? "ng;" : ""),
                            ["dbg"] = new Dictionary<string, object>
                            {
                                ["baseUnlock"] = baseData != null ? baseData.unlockDay : -1,
                                ["catUnlock"] = catItem != null ? catItem.unlockDay : -1,
                                ["catUnlocked"] = catItem != null && catItem.unlocked,
                                ["baseUnlocked"] = baseItem != null && baseItem.unlocked,
                                ["catCost"] = catItem != null ? catItem.cost : -1,
                                ["baseCatCost"] = baseItem != null ? baseItem.cost : -1,
                                ["baseDataCost"] = baseData != null ? baseData.cost : -1,
                                ["ngHas"] = ngItem != null ? ngItem.hasTrue : false,
                                ["baseNgHas"] = baseNg != null ? baseNg.hasTrue : false,
                                ["trueCostEngine"] = trueCost.HasValue ? trueCost.Value : -1,
                                ["trueDataCost"] = trueData != null ? trueData.cost : -1,
                                ["trueDataRole"] = trueData != null ? trueData.towerRole.ToString() : "null",
                                ["baseType"] = baseData != null ? baseData.buildingType.ToString() : "null",
                                ["unlockName"] = R5Data.UnlockName(def.id),
                                ["dataName"] = data != null ? data.name : null,
                                ["baseIdR"] = r3.BaseId(data),
                            },
                        });
                }
            }
            Check("r6 all 32 skin data load", totalSkinsOk == 32 && totalSkinsBad == 0, "ok=" + totalSkinsOk + " bad=" + totalSkinsBad);

            // UI selection: residence skin and commerce skin
            yield return R6OpenCatalog();
            yield return F9GotoCard("r59_fisher_cottage", false);
            Check("r6 res skin card found", f9CardOk, "idx=" + f9CardIdx);
            if (f9CardOk)
            {
                Vector2 cc;
                ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cc);
                ClickSafe("r6-card-res-skin", cc);
                yield return WaitReal(0.5f);
                Check("r6 res skin select placement", ui.placement.CurrentMode == R5PlacementUi.Mode.Place
                    && ui.bm.SelectedBuilding != null && ui.bm.SelectedBuilding.name == "r59_fisher_cottage",
                    "mode=" + ui.placement.CurrentMode + " sel=" + (ui.bm.SelectedBuilding != null ? ui.bm.SelectedBuilding.name : "null"));
                yield return F9CancelPlacement();
            }
            yield return R6OpenCatalog();
            yield return F9GotoCard("r60_ice_cream", false);
            Check("r6 com skin card found", f9CardOk, "idx=" + f9CardIdx);
            if (f9CardOk)
            {
                Vector2 cc;
                ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cc);
                ClickSafe("r6-card-com-skin", cc);
                yield return WaitReal(0.5f);
                Check("r6 com skin select placement", ui.placement.CurrentMode == R5PlacementUi.Mode.Place
                    && ui.bm.SelectedBuilding != null && ui.bm.SelectedBuilding.name == "r60_ice_cream",
                    "mode=" + ui.placement.CurrentMode + " sel=" + (ui.bm.SelectedBuilding != null ? ui.bm.SelectedBuilding.name : "null"));
                yield return F9CancelPlacement();
            }

            yield return BeginRt(2340, 1080);
            yield return WaitFrames(4);
            ui.catalog.OpenAt(0, 3);
            yield return WaitReal(0.5f);
            yield return Grab("r6_catalog_res_skins.png");
            ui.catalog.OpenAt(1, 3);
            yield return WaitReal(0.5f);
            yield return Grab("r6_catalog_com_skins.png");
            ui.catalog.Close();
            yield return WaitReal(0.3f);
            yield return EndRt();
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r6-catalog-1", ["skinsOk"] = totalSkinsOk, ["skinsBad"] = totalSkinsBad,
                ["catalogCounts"] = new Dictionary<string, object>
                {
                    ["residence"] = R5Data.CatalogItems("residence", true, false).Count,
                    ["commerce"] = R5Data.CatalogItems("commerce", true, false).Count,
                    ["production"] = R5Data.CatalogItems("production", true, false).Count,
                    ["public"] = R5Data.CatalogItems("public", true, false).Count,
                    ["scenery"] = R5Data.CatalogItems("scenery", true, false).Count,
                    ["road"] = R5Data.CatalogItems("road", true, false).Count,
                },
                ["skins"] = skinReport,
            };
            R6Write("r6_catalog_report.json", rep);
        }

        private IEnumerator R6CancelPlacementUi()
        {
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.None)
            {
                Vector2 cancelC;
                if (BoundsCenter("placement.cancel", out cancelC)) ClickSafe("r6-cancel", cancelC);
                yield return WaitReal(0.45f);
            }
            if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Building)
            {
                ui.CancelPlacement();
                yield return WaitReal(0.35f);
            }
            if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.3f); }
        }

        private IEnumerator R6PlaceSelectedSkin(string skinId, bool rotate)
        {
            int placedUid = -1, px = -1, py = -1;
            r6LastUid = -1; r6LastPx = -1; r6LastPy = -1;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            ER3Building fountain = e.fountain;
            BuildingData data = R5Data.DataFor(skinId, false);
            if (data == null || fountain == null) yield break;
            yield return R6OpenCatalog();
            yield return F9GotoCard(skinId, false);
            if (!f9CardOk) { Debug.Log("[R6Scenario] card not found " + skinId); yield break; }
            Vector2 cardC;
            if (!ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cardC)) yield break;
            ClickSafe("r6-card-" + skinId, cardC);
            yield return WaitReal(0.5f);
            bool sel = ui.placement.CurrentMode == R5PlacementUi.Mode.Place && ui.bm.SelectedBuilding != null && ui.bm.SelectedBuilding.name == skinId;
            Check("r6 select placement " + skinId, sel, "mode=" + ui.placement.CurrentMode + " sel=" + (ui.bm.SelectedBuilding != null ? ui.bm.SelectedBuilding.name : "null"));
            if (!sel) yield break;
            if (rotate)
            {
                Vector2 rc;
                if (ui.placement.TryGetChipCenterSafe("rotate", out rc))
                {
                    ClickSafe("r6-rotate-" + skinId, rc);
                    yield return WaitReal(0.3f);
                }
            }
            // invalid preview over the fountain interior
            Vector2Int interior = FountainZone.InteriorCells[0];
            Vector2 fcell = CellPx(interior.x, interior.y);
            ui.bm.ExternalSetPreviewAt(fcell);
            yield return WaitReal(0.35f);
            Check("r6 invalid preview denied " + skinId, !ui.bm.PreviewCanBuild && !string.IsNullOrEmpty(ui.bm.PreviewDenyReason),
                "can=" + ui.bm.PreviewCanBuild + " reason=" + ui.bm.PreviewDenyReason);
            BuildingData fd = FindValidCell(skinId, fountain.x, fountain.y, false, out px, out py);
            Check("r6 valid cell found " + skinId + " " + px + "," + py, fd != null && px >= 0);
            if (px < 0) { yield return R6CancelPlacementUi(); yield break; }
            double fundsBefore = R5Data.Funds();
            float t0 = Time.unscaledTime;
            ui.bm.ExternalSetPreviewAt(CellPx(px, py));
            yield return WaitReal(0.4f);
            bool previewOk = ui.bm.HasPreview && ui.bm.PreviewCell.x == px && ui.bm.PreviewCell.y == py && ui.bm.PreviewCanBuild;
            string label = ui.placement.LabelText;
            Check("r6 preview valid " + skinId, previewOk,
                "cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " can=" + ui.bm.PreviewCanBuild + " reason=" + ui.bm.PreviewDenyReason + " label=" + label);
            if (!previewOk) { yield return R6CancelPlacementUi(); yield break; }
            yield return WaitReal(0.15f);
            string shot = "skin_place_preview_" + skinId + ".png";
            yield return ShotWin(shot);
            int countBefore = e.buildings.Count;
            Vector2 conf;
            if (!BoundsCenter("placement.confirm", out conf)) { Check("r6 confirm bounds " + skinId, false); yield return R6CancelPlacementUi(); yield break; }
            ClickSafe("r6-confirm-" + skinId, conf);
            yield return WaitReal(0.6f);
            double elapsed = Time.unscaledTime - t0;
            ER3Building placed = null;
            if (e.buildings.Count == countBefore + 1) placed = e.buildings[e.buildings.Count - 1];
            bool okPlace = placed != null && e.by_uid.ContainsKey(placed.uid) && ui.bm.SelectedBuilding == null;
            Check("r6 placed " + skinId, okPlace, placed != null ? "uid=" + placed.uid + " bid=" + placed.bid + " x=" + placed.x + "," + placed.y + " state=" + placed.state : "count=" + e.buildings.Count);
            if (placed != null)
            {
                placedUid = placed.uid;
                BuildingInstance inst = r3.InstanceForUid(placedUid);
                double unitCost = R5Data.UnitCost(data);
                Check("r6 economy mapping " + skinId, placed.bid == R6SkinCatalogBase(skinId) && r3.SkinIdForUid(placedUid) == skinId
                    && inst != null && inst.GetBuildingData() != null && inst.GetBuildingData().name == skinId
                    && Math.Abs(unitCost - data.cost) < 0.01,
                    "bid=" + placed.bid + " skin=" + r3.SkinIdForUid(placedUid) + " inst=" + (inst != null && inst.GetBuildingData() != null ? inst.GetBuildingData().name : "null")
                    + " cost=" + unitCost + " dataCost=" + data.cost);
                Check("r6 charge matches base rule " + skinId, Math.Abs((R5Data.Funds() - fundsBefore) + unitCost) <= FundsTol(elapsed),
                    "funds=" + R5Data.Funds().ToString("0.##") + " before=" + fundsBefore.ToString("0.##") + " cost=" + unitCost.ToString("0.##"));
                if (rotate)
                {
                    R56Storefront store = inst != null ? inst.GetComponent<R56Storefront>() : null;
                    Check("r6 orientation applied " + skinId, store != null && store.State == 1, "state=" + (store != null ? store.State : -1));
                }
            }
            yield return WaitReal(0.3f);
            yield return ShotWin("skin_placed_" + skinId + ".png");
            r6LastUid = placedUid;
            r6LastPx = placedUid > 0 ? px : -1;
            r6LastPy = placedUid > 0 ? py : -1;
        }

        private static string R6SkinCatalogBase(string skinId)
        {
            string b;
            return R6SkinCatalog.TryBaseId(skinId, out b) ? b : null;
        }

        private IEnumerator RunR6SkinSave()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            Check("r6 save isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            Check("r6 save formal", EconomyR3Mode.Enabled && R5Data.R3 && R6Integration.TownActive);
            yield return PrepareDay(7);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            e.funds = 12000;
            r3.SyncHud();
            yield return WaitReal(0.3f);
            yield return R6PlaceSelectedSkin("r59_fisher_cottage", false);
            int uid1 = r6LastUid, px1 = r6LastPx, py1 = r6LastPy;
            yield return WaitActive(10f);
            yield return R6PlaceSelectedSkin("r60_seafood_restaurant", true);
            int uid2 = r6LastUid, px2 = r6LastPx, py2 = r6LastPy;
            yield return WaitActive(10f);
            Check("r6 two skins placed", uid1 > 0 && uid2 > 0, "uid1=" + uid1 + "@" + px1 + "," + py1 + " uid2=" + uid2 + "@" + px2 + "," + py2);
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.SaveGameState();
            yield return null;
            string savePath = SaveManager.GetSaveFilePath();
            bool hasSave = SaveManager.HasSaveData() && File.Exists(savePath);
            string saveText = hasSave ? File.ReadAllText(savePath) : "";
            Check("r6 save written", hasSave && saveText.Contains("r6_skins") && saveText.Contains("r59_fisher_cottage") && saveText.Contains("r60_seafood_restaurant"),
                "path=" + savePath + " len=" + saveText.Length);
            if (hasSave) File.WriteAllText(Path.Combine(outDir, "saved_savegame.json"), saveText, Encoding.UTF8);
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r6-skin-save-1", ["day"] = gm != null ? gm.day : -1,
                ["funds"] = e.funds, ["uid1"] = uid1, ["x1"] = px1, ["y1"] = py1,
                ["uid2"] = uid2, ["x2"] = px2, ["y2"] = py2,
                ["buildings"] = e.buildings.Count,
            };
            R6Write("r6_skin_save_report.json", rep);
        }

        private IEnumerator R6ContinueFromMenu()
        {
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline"
                && F9FindComp("WaterlineMenuController") != null, 30f);
            yield return WaitReal(1.5f);
            object mc = F9FindComp("WaterlineMenuController");
            bool hasSave = F9BoolProp(mc, "HasSaveState");
            bool contVisible = F9BoolProp(mc, "ContinueVisible");
            int savedDay = F9IntProp(mc, "SavedDay");
            Check("r6 menu continue visible", mc != null && hasSave && contVisible, "has=" + hasSave + " vis=" + contVisible + " day=" + savedDay);
            int dayBefore = GameManager.Instance != null ? GameManager.Instance.day : -1;
            if (mc != null && contVisible)
            {
                F9Call(mc, "ClickButton", 0);
            }
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null
                && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                && GameManager.Instance.CurrentState == GameState.Normal, 30f);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.5f); }
            yield return WaitReal(0.4f);
            Check("r6 continue entered game", SceneManager.GetActiveScene().name == "SampleScene"
                && GameManager.Instance != null && GameManager.Instance.day == savedDay
                && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                && EconomyR3Runtime.Instance.engine.day == savedDay,
                "menuDay=" + savedDay + " gmDay=" + (GameManager.Instance != null ? GameManager.Instance.day : -1)
                + " engDay=" + (EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null ? EconomyR3Runtime.Instance.engine.day : -1));
        }

        private Dictionary<string, Dictionary<string, object>> R6SavedRows(out Dictionary<string, object> engState)
        {
            engState = null;
            var rows = new Dictionary<string, Dictionary<string, object>>();
            SaveData sd = SaveManager.LoadGame();
            if (sd == null || string.IsNullOrEmpty(sd.economyR3State)) return rows;
            var root = J.Obj(ER3Json.Parse(sd.economyR3State));
            if (root == null) return rows;
            engState = J.Obj(root, "engine");
            var arr = J.Arr(engState, "buildings");
            if (arr == null) return rows;
            foreach (object o in arr)
            {
                var b = o as Dictionary<string, object>;
                if (b == null) continue;
                rows[J.Int(b, "uid").ToString()] = b;
            }
            return rows;
        }

        private IEnumerator RunR6SkinLoad()
        {
            Check("r6 load isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            yield return R6ContinueFromMenu();
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r6 load runtime", false); yield break; }
            ER3Engine e = r3.engine;
            Dictionary<string, object> engState;
            var savedRows = R6SavedRows(out engState);
            var skinObj = J.Obj(J.Obj(ER3Json.Parse(SaveManager.LoadGame().economyR3State)), "r6_skins");
            Check("r6 loaded saved skin map", skinObj != null && skinObj.Count == 2 && e.buildings.Count == savedRows.Count,
                "skins=" + (skinObj != null ? skinObj.Count : -1) + " saved=" + savedRows.Count + " live=" + e.buildings.Count);
            int uid1 = -1, uid2 = -1;
            string skin1 = null, skin2 = null;
            if (skinObj != null)
            {
                foreach (var kv in skinObj)
                {
                    int suid;
                    if (!int.TryParse(kv.Key, out suid)) continue;
                    string sid = kv.Value as string;
                    ER3Building eb;
                    BuildingInstance inst = r3.InstanceForUid(suid);
                    if (r3.engine.by_uid.TryGetValue(suid, out eb) && eb.bid == R6SkinCatalogBase(sid)
                        && inst != null && inst.GetBuildingData() != null && inst.GetBuildingData().name == sid
                        && r3.SkinIdForUid(suid) == sid)
                    {
                        if (sid == "r59_fisher_cottage") { uid1 = suid; skin1 = sid; }
                        if (sid == "r60_seafood_restaurant") { uid2 = suid; skin2 = sid; }
                    }
                }
            }
            foreach (var kv in savedRows)
            {
                int suid;
                if (!int.TryParse(kv.Key, out suid)) continue;
                ER3Building eb;
                if (!e.by_uid.TryGetValue(suid, out eb)) continue;
                BuildingInstance inst = r3.InstanceForUid(suid);
                bool skinRow = skinObj != null && skinObj.ContainsKey(kv.Key);
                string wantName = skinRow ? skinObj[kv.Key] as string : null;
                if (skinRow && (inst == null || inst.GetBuildingData() == null || inst.GetBuildingData().name != wantName))
                    Check("r6 load visual mismatch uid=" + suid, false);
            }
            Check("r6 loaded two skins", uid1 > 0 && uid2 > 0 && skin1 != null && skin2 != null, "uid1=" + uid1 + " uid2=" + uid2);
            Check("r6 loaded funds close", Math.Abs(R5Data.Funds() - J.Num(engState, "funds")) <= FundsTol(3f),
                "live=" + R5Data.Funds().ToString("0.##") + " saved=" + J.Num(engState, "funds").ToString("0.##"));
            if (uid1 < 0 || uid2 < 0) yield break;

            // Move R59 skin via detail UI + touch + confirm.
            ER3Building b1;
            e.by_uid.TryGetValue(uid1, out b1);
            BuildingInstance inst1 = r3.InstanceForUid(uid1);
            string expectTitle = R5Data.UnlockName(skin1);
            ui.OpenDetailFor(inst1);
            yield return WaitReal(0.55f);
            Check("r6 detail skin title", ui.detail.IsOpen && ui.detail.Uid == uid1 && ui.detail.TitleText == expectTitle,
                "open=" + ui.detail.IsOpen + " title=" + ui.detail.TitleText + " want=" + expectTitle);
            Vector2 moveC;
            Check("r6 detail move bounds", BoundsCenter("detail.move", out moveC));
            for (int i = 0; i < 10 && !ui.bm.IsInMoveMode; i++)
            {
                if (BoundsCenter("detail.move", out moveC)) ClickSafe("r6-detail-move", moveC);
                yield return WaitReal(0.45f);
            }
            Check("r6 move mode active", ui.bm.IsInMoveMode && !ui.detail.IsOpen);
            int tx = -1, ty = -1, bestD = int.MaxValue;
            ui.touch.InjectMode = true;
            for (int rr = 1; rr <= 14 && tx < 0; rr++)
            {
                for (int dy = -rr; dy <= rr; dy++)
                    for (int dx = -rr; dx <= rr; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != rr) continue;
                        int x = b1.x + dx, y = b1.y + dy;
                        if (x == b1.x && y == b1.y) continue;
                        if (!r3.CanMoveTo(inst1, x, y)) continue;
                        Vector2 sp = CellPx(x, y);
                        if (sp.x < 0.12f * Screen.width || sp.x > 0.72f * Screen.width || sp.y < 0.22f * Screen.height || sp.y > 0.78f * Screen.height) continue;
                        if (ui.touch.IsOverUi(sp)) continue;
                        int d = dx * dx + dy * dy;
                        if (d < bestD) { bestD = d; tx = x; ty = y; }
                    }
            }
            Check("r6 move target cell " + tx + "," + ty, tx >= 0);
            if (tx >= 0)
            {
                Vector2 tpx = CellPx(tx, ty);
                double fundsBeforeMove = R5Data.Funds();
                ui.touch.InjectDown(90, tpx); yield return null;
                ui.touch.InjectMove(90, tpx + new Vector2(10f, 0f)); yield return null;
                ui.touch.InjectMove(90, tpx); yield return null; yield return WaitReal(0.25f);
                ui.touch.InjectUp(90, tpx); yield return WaitReal(0.3f);
                Check("r6 carry target matches", ui.bm.CarriedTarget.x == tx && ui.bm.CarriedTarget.y == ty && ui.bm.PreviewCanBuild,
                    "carried=" + ui.bm.CarriedTarget.x + "," + ui.bm.CarriedTarget.y + " can=" + ui.bm.PreviewCanBuild + " reason=" + ui.bm.PreviewDenyReason);
                Vector2 conf;
                if (BoundsCenter("placement.confirm", out conf)) ClickSafe("r6-move-confirm", conf);
                yield return WaitReal(0.6f);
                ER3Building moved;
                bool movedOk = e.by_uid.TryGetValue(uid1, out moved) && moved.x == tx && moved.y == ty;
                BuildingInstance instAfter = r3.InstanceForUid(uid1);
                Check("r6 moved skin kept uid/visual", movedOk && r3.SkinIdForUid(uid1) == skin1
                    && instAfter != null && instAfter.GetBuildingData() != null && instAfter.GetBuildingData().name == skin1,
                    moved != null ? "x=" + moved.x + "," + moved.y + " skin=" + r3.SkinIdForUid(uid1) : "missing");
                Check("r6 move no charge", Math.Abs(R5Data.Funds() - fundsBeforeMove) <= FundsTol(1.6f));
                yield return ShotWin("skin_move_after.png");
            }
            ui.touch.InjectMode = false;

            // Demolish R60 skin via detail modal.
            BuildingInstance inst2 = r3.InstanceForUid(uid2);
            string expect2 = R5Data.UnlockName(skin2);
            ui.OpenDetailFor(inst2);
            yield return WaitReal(0.55f);
            Check("r6 detail skin title 2", ui.detail.IsOpen && ui.detail.Uid == uid2 && ui.detail.TitleText == expect2,
                "title=" + ui.detail.TitleText + " want=" + expect2);
            Vector2 demC;
            if (BoundsCenter("detail.demolish", out demC)) ClickSafe("r6-detail-demolish", demC);
            yield return WaitReal(0.5f);
            Check("r6 demolish modal", ui.placement.ModalOpen && ui.placement.DemolishRefund > 0, "refund=" + ui.placement.DemolishRefund);
            yield return ShotWin("skin_demolish_modal.png");
            int refund = ui.placement.DemolishRefund;
            double fundsBeforeDem = R5Data.Funds();
            float tDem = Time.unscaledTime;
            Vector2 mOk;
            if (ui.placement.TryGetModalCenterSafe(true, out mOk)) ClickSafe("r6-modal-ok", mOk);
            yield return WaitReal(0.6f);
            double elapsedDem = Time.unscaledTime - tDem;
            Check("r6 demolished R60 skin", !e.by_uid.ContainsKey(uid2) && r3.InstanceForUid(uid2) == null && r3.SkinIdForUid(uid2) == null);
            Check("r6 demolish refund paid", Math.Abs((R5Data.Funds() - fundsBeforeDem) - refund) <= FundsTol(elapsedDem),
                "refund=" + refund + " delta=" + (R5Data.Funds() - fundsBeforeDem).ToString("0.##"));
            yield return ShotWin("skin_after_demolish.png");
            if (gm != null) gm.SaveGameState();
            yield return null;
            var expect = new Dictionary<string, object>
            {
                ["uid1"] = uid1, ["skin1"] = skin1, ["x1"] = tx, ["y1"] = ty,
                ["uid2"] = uid2, ["skin2"] = skin2,
            };
            R6Write("r6_skin_load_report.json", expect);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(SaveManager.GetSaveFilePath()), SkinExpectFile),
                ER3Json.Write(expect, false), Encoding.UTF8);
        }

        private IEnumerator RunR6SkinRestart()
        {
            Check("r6 restart isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            string expectPath = Path.Combine(Path.GetDirectoryName(SaveManager.GetSaveFilePath()), SkinExpectFile);
            Dictionary<string, object> expect = null;
            if (File.Exists(expectPath))
            {
                try { expect = J.Obj(ER3Json.Parse(File.ReadAllText(expectPath))); } catch { }
            }
            yield return R6ContinueFromMenu();
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r6 restart runtime", false); yield break; }
            ER3Engine e = r3.engine;
            Check("r6 restart expect file", expect != null);
            if (expect == null) yield break;
            int uid1 = J.Int(expect, "uid1"), uid2 = J.Int(expect, "uid2");
            int tx = J.Int(expect, "x1"), ty = J.Int(expect, "y1");
            string skin1 = J.Str(expect, "skin1"), skin2 = J.Str(expect, "skin2");
            ER3Building b1;
            bool has1 = e.by_uid.TryGetValue(uid1, out b1);
            BuildingInstance inst1 = r3.InstanceForUid(uid1);
            Check("r6 restart moved skin restored", has1 && b1.x == tx && b1.y == ty
                && inst1 != null && inst1.GetBuildingData() != null && inst1.GetBuildingData().name == skin1
                && r3.SkinIdForUid(uid1) == skin1,
                has1 ? "x=" + b1.x + "," + b1.y + " want=" + tx + "," + ty + " skin=" + r3.SkinIdForUid(uid1) : "missing uid=" + uid1);
            Check("r6 restart demolished skin absent", !e.by_uid.ContainsKey(uid2) && r3.InstanceForUid(uid2) == null && r3.SkinIdForUid(uid2) == null,
                "uid2=" + uid2 + " buildings=" + e.buildings.Count);
            Dictionary<string, object> engState;
            var saved = R6SavedRows(out engState);
            Check("r6 restart save consistent", saved.Count == e.buildings.Count && saved.ContainsKey(uid1.ToString()) && !saved.ContainsKey(uid2.ToString()),
                "saved=" + saved.Count + " live=" + e.buildings.Count);
            if (inst1 != null)
            {
                ui.OpenDetailFor(inst1);
                yield return WaitReal(0.5f);
                string want = R5Data.UnlockName(skin1);
                Check("r6 restart skin detail title", ui.detail.IsOpen && ui.detail.TitleText == want, "title=" + ui.detail.TitleText + " want=" + want);
                yield return ShotWin("skin_restart_detail.png");
                ui.detail.Close();
                yield return WaitReal(0.3f);
            }
            yield return ShotWin("skin_restart_town.png");
        }

        private IEnumerator RunR6LoadCheck()
        {
            Check("r6 compat isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            yield return R6ContinueFromMenu();
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r6 compat runtime", false); yield break; }
            ER3Engine e = r3.engine;
            string expDayStr = EconomyR3Mode.ArgValue("-r6expectDay");
            int expectDay = -1;
            if (!string.IsNullOrEmpty(expDayStr)) int.TryParse(expDayStr, out expectDay);
            Check("r6 compat day restored", expectDay < 0 || gm.day == expectDay, "gm=" + gm.day + " eng=" + e.day + " expect=" + expectDay);
            Check("r6 compat buildings loaded", e.buildings.Count >= 1, "buildings=" + e.buildings.Count);
            var rows = new List<object>();
            foreach (ER3Building b in e.buildings)
            {
                BuildingInstance inst = r3.InstanceForUid(b.uid);
                rows.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                    ["state"] = b.state, ["is_true"] = b.is_true,
                    ["visual"] = inst != null && inst.GetBuildingData() != null ? inst.GetBuildingData().name : null,
                    ["skin"] = r3.SkinIdForUid(b.uid),
                });
            }
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r6-load-check-1", ["day"] = gm.day, ["engineDay"] = e.day, ["funds"] = e.funds,
                ["ng"] = gm.isNewGamePlus, ["buildings"] = rows,
                ["skinCount"] = R6SkinCount(r3),
            };
            R6Write("r6_load_report.json", rep);
        }

        private static int R6SkinCount(EconomyR3Runtime r3)
        {
            if (r3 == null || r3.engine == null) return 0;
            int n = 0;
            foreach (ER3Building b in r3.engine.buildings) if (r3.SkinIdForUid(b.uid) != null) n++;
            return n;
        }

        private IEnumerator RunR6BadSave()
        {
            Check("r6 badsave isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline"
                && F9FindComp("WaterlineMenuController") != null, 30f);
            yield return WaitReal(1.5f);
            object mc = F9FindComp("WaterlineMenuController");
            bool hasSave = F9BoolProp(mc, "HasSaveState");
            bool contVisible = F9BoolProp(mc, "ContinueVisible");
            Check("r6 badsave menu sees save", mc != null && hasSave && contVisible, "has=" + hasSave + " vis=" + contVisible);
            if (mc != null && contVisible) F9Call(mc, "ClickButton", 0);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null
                && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                && GameManager.Instance.CurrentState == GameState.Normal, 30f);
            yield return WaitActive(20f);
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            bool newGame = gm != null && r3 != null && r3.engine != null && gm.day == 1 && r3.engine.day == 1
                && r3.engine.buildings.Count == 1 && r3.engine.buildings[0].bid == "fountain";
            Check("r6 badsave fallback new game", newGame,
                gm != null && r3 != null && r3.engine != null ? "day=" + gm.day + " engDay=" + r3.engine.day + " b=" + r3.engine.buildings.Count : "no runtime");
            string dir = Path.GetDirectoryName(SaveManager.GetSaveFilePath());
            int backups = 0;
            try { backups = Directory.GetFiles(dir, "savegame.r3_corrupt_*.json").Length; } catch { }
            string[] anyBackup = { };
            try { anyBackup = Directory.GetFiles(dir, "*r3_corrupt*"); } catch { }
            Check("r6 badsave backup kept", backups > 0 || anyBackup.Length > 0, "dir=" + dir + " backups=" + anyBackup.Length);
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r6-badsave-1", ["newGame"] = newGame, ["notice"] = r3 != null ? r3.notice : null,
                ["backupFiles"] = anyBackup.Length,
            };
            R6Write("r6_badsave_report.json", rep);
        }

        // Scenario staging: keep the engine conservation ledger consistent.
        private static void R6SetFunds(ER3Engine e, double target)
        {
            if (e == null) return;
            double delta = target - e.funds;
            e.funds = target;
            if (e.day_stats != null && delta != 0.0)
                e.day_stats["refund"] = Convert.ToDouble(e.day_stats["refund"]) + delta;
        }

        private IEnumerator RunR6Ending()
        {
            string kind = EconomyR3Mode.ArgValue("-r6ending") ?? "good";
            if (kind != "good" && kind != "bad" && kind != "true") kind = "good";
            Check("r6 ending isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            if (kind == "true")
            {
                GameManager.IsNewGamePlusPending = true;
                SceneManager.LoadScene("SampleScene");
                yield return null; yield return null;
                yield return F9Wait(() => GameManager.Instance != null && GameManager.Instance.isNewGamePlus
                    && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                    && EconomyR3Runtime.Instance.engine.ng, 25f);
                yield return WaitActive(25f);
                if (cam == null) cam = Camera.main;
                if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            }
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r6 ending engine", false); yield break; }
            ER3Engine e = r3.engine;
            if (kind == "good")
            {
                yield return PrepareDay(9);
                R6SetFunds(e, 20000);
                r3.SyncHud();
                yield return R6PlaceSelectedSkin("r60_seafood_restaurant", false);
                int u1 = r6LastUid, x1 = r6LastPx, y1 = r6LastPy;
                yield return WaitActive(10f);
                yield return R6PlaceSelectedSkin("r60_ice_cream", false);
                int u2 = r6LastUid, x2 = r6LastPx, y2 = r6LastPy;
                yield return WaitActive(10f);
                // remove any residents so the staged good ending uses a no-residence town
                Check("r6 ending good staged shops", u1 > 0 && u2 > 0, "u1=" + u1 + " u2=" + u2 + " pop=" + e.TotalPop());
            }
            else if (kind == "bad")
            {
                yield return PrepareDay(1);
                R6SetFunds(e, 100);
                r3.SyncHud();
                Check("r6 ending bad empty town", e.buildings.Count == 1 && e.buildings[0].bid == "fountain", "b=" + e.buildings.Count);
            }
            else
            {
                yield return PrepareDay(9);
                R6SetFunds(e, 30000);
                r3.SyncHud();
                ER3Building f = e.fountain;
                int hx, hy, rx, ry;
                BuildingData hd = FindValidCell("heart_of_sea", f.x, f.y, false, out hx, out hy);
                int hu = hd != null && hx >= 0 ? TrySpawn("heart_of_sea", hx, hy) : -1;
                // Staging only: connect a road from fountain so the residence has population.
                for (int k = 0; k < 4; k++)
                {
                    int roadX = 35 + k * 2;
                    if (CanPlace("road", roadX, 52)) TrySpawn("road", roadX, 52);
                }
                BuildingData rd = FindValidCell("harbor_hut", 40, 54, false, out rx, out ry);
                int ru = rd != null && rx >= 0 ? TrySpawn("harbor_hut", rx, ry) : -1;
                if (hu >= 0) e.by_uid[hu].state = 1;
                if (ru >= 0) e.by_uid[ru].state = 1;
                e.dirty = true;
                e.EnsureComputed();
                r3.SyncHud();
                r3.SyncAllVisuals();
                Check("r6 ending true staged", gm.isNewGamePlus && e.ng && hu > 0 && ru > 0 && e.TotalPop() > 0,
                    "ng=" + e.ng + " heart=" + hu + "@" + hx + "," + hy + " res=" + ru + "@" + rx + "," + ry + " pop=" + e.TotalPop());
            }
            yield return WaitReal(0.3f);
            yield return ShotWin("ending_" + kind + "_staged.png");
            gm.JumpToFinale();
            float deadline = Time.unscaledTime + (kind == "true" ? 260f : 180f);
            bool sawFinale = false;
            bool endingSeen = false;
            string title = "", body = "", stats = "", stats2 = "";
            while (Time.unscaledTime < deadline)
            {
                yield return null;
                if (gm.CurrentState == GameState.Finale) sawFinale = true;
                if (kind == "true")
                {
                    PurificationAura aura = FindObjectOfType<PurificationAura>();
                    if (aura != null) { aura.radius = 100f; aura.purificationRate = 100f; }
                }
                FinalePresentation pres = FindObjectOfType<FinalePresentation>();
                if (pres == null) continue;
                Button retBtn; string t, b, s1, s2;
                if (!F9EndingReady(pres, out retBtn, out t, out b, out s1, out s2)) continue;
                endingSeen = true; title = t; body = b; stats = s1; stats2 = s2;
                string typ = title == "真结局" ? "true" : title == "坏结局" ? "bad" : title == "好结局" ? "good" : "unknown";
                Check("r6 ending " + kind + " reached", typ == kind, "title=" + title + " typ=" + typ);
                yield return WaitReal(0.4f);
                yield return ShotWin("ending_" + kind + ".png");
                yield return WaitReal(1.2f);
                bool flag = SaveManager.HasCompletionFlag();
                bool saveExists = SaveManager.HasSaveData();
                if (kind == "true") Check("r6 ending true clears save/flag", !flag && !saveExists, "flag=" + flag + " save=" + saveExists);
                else if (kind == "good") Check("r6 ending good sets flag", flag, "flag=" + flag + " save=" + saveExists);
                var rep = new Dictionary<string, object>
                {
                    ["schema"] = "r6-ending-1", ["kind"] = kind, ["sawFinale"] = sawFinale,
                    ["title"] = title, ["body"] = body, ["stats"] = stats, ["stats2"] = stats2,
                    ["completionFlag"] = flag, ["saveExists"] = saveExists,
                    ["staged"] = true, ["note"] = kind == "good" ? "staged no-residence town; populated good path covered by r5_full9" : "staged state for ending branch verification",
                };
                R6Write("r6_ending_" + kind + "_report.json", rep);
                break;
            }
            if (!endingSeen)
            {
                Check("r6 ending " + kind + " reached", false, "state=" + gm.CurrentState + " finale=" + sawFinale);
            }
        }

        private static object R6V(Vector2 v)
        {
            return new Dictionary<string, object> { ["x"] = Math.Round(v.x, 2), ["y"] = Math.Round(v.y, 2) };
        }

        private IEnumerator RunR6FreeBuildProbe()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.6f);
            Check("r6 freebuild probe active", ui != null && ui.Active && !R5Data.R3 && FreeBuildMode.Active,
                "active=" + (ui != null && ui.Active) + " r3=" + R5Data.R3 + " free=" + FreeBuildMode.Active);
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r6-freebuild-probe-1", ["width"] = Screen.width, ["height"] = Screen.height,
                ["metaW"] = ui.Meta.W, ["metaH"] = ui.Meta.H, ["u"] = ui.Meta.u,
                ["injected"] = R59LabRuntime.InjectedCount, ["town"] = R6Integration.TownActive, ["r57"] = R57RoadStyle.RuntimeActive,
                ["defaultFree"] = R6Integration.DefaultFreeBuild, ["labR59"] = R59LabRuntime.IsEnabled,
                ["cam"] = cam != null ? (object)new Dictionary<string, object>
                {
                    ["ortho"] = cam.orthographic, ["size"] = cam.orthographicSize,
                    ["x"] = cam.transform.position.x, ["y"] = cam.transform.position.y,
                } : null,
            };
            var bounds0 = new Dictionary<string, object>();
            foreach (var kv in ui.CollectLayoutBounds()) bounds0[kv.Key] = R6V(ui.SafeToScreen(kv.Value.center));
            rep["bounds"] = bounds0;

            var tabs = new Dictionary<string, object>();
            ui.catalog.Open(0);
            yield return WaitReal(0.5f);
            for (int i = 0; i < 6; i++)
            {
                Vector2 c;
                if (ui.catalog.TryGetTabCenterSafe(i, out c)) tabs[R5Data.Categories[i]] = R6V(ui.SafeToScreen(c));
            }
            rep["tabs"] = tabs;
            Vector2 closeC;
            if (ui.catalog.TryGetCloseCenterSafe(out closeC)) rep["close"] = R6V(ui.SafeToScreen(closeC));
            Rect vp;
            if (ui.catalog.TryGetViewportRectSafe(out vp))
            {
                rep["viewport"] = new Dictionary<string, object>
                {
                    ["left"] = R6V(ui.SafeToScreen(new Vector2(vp.xMin + vp.width * 0.12f, vp.center.y))),
                    ["right"] = R6V(ui.SafeToScreen(new Vector2(vp.xMax - vp.width * 0.12f, vp.center.y))),
                    ["centerY"] = R6V(ui.SafeToScreen(vp.center)),
                };
            }
            var cats = new Dictionary<string, object>();
            for (int c = 0; c < 6; c++)
            {
                string cat = R5Data.Categories[c];
                ui.catalog.OpenAt(c, 0);
                yield return WaitReal(0.45f);
                var items = R5Data.CatalogItems(cat, false, false);
                int pages = ui.catalog.PageCountForCurrentCat;
                var slots = new List<object>();
                for (int slot = 0; slot < 5 && slot < items.Count; slot++)
                {
                    Vector2 sc;
                    if (ui.catalog.TryGetCardCenterSafe(slot, out sc)) slots.Add(R6V(ui.SafeToScreen(sc)));
                }
                var itemList = new List<object>();
                for (int i = 0; i < items.Count; i++)
                {
                    if (!R6SkinCatalog.IsSkin(items[i].id)) continue;
                    itemList.Add(new Dictionary<string, object>
                    {
                        ["id"] = items[i].id, ["name"] = items[i].name, ["index"] = i,
                        ["page"] = i / 5, ["slot"] = i % 5, ["cost"] = items[i].cost, ["w"] = items[i].w, ["h"] = items[i].h,
                    });
                }
                cats[cat] = new Dictionary<string, object>
                {
                    ["count"] = items.Count, ["pages"] = pages, ["slotCenters"] = slots, ["skinItems"] = itemList,
                };
            }
            rep["cats"] = cats;

            // Placement layout bounds: pick first R59 residence via catalog UI.
            ui.catalog.OpenAt(0, 0);
            yield return WaitReal(0.35f);
            var resItems = R5Data.CatalogItems("residence", false, false);
            int fisherIdx = -1;
            for (int i = 0; i < resItems.Count; i++) if (resItems[i].id == "r59_fisher_cottage") { fisherIdx = i; break; }
            if (fisherIdx >= 0)
            {
                ui.catalog.OpenAt(0, fisherIdx / 5);
                yield return WaitReal(0.45f);
                Vector2 cc;
                if (ui.catalog.TryGetCardCenterSafe(fisherIdx, out cc)) ClickSafe("r6-probe-card", cc);
                yield return WaitReal(0.55f);
                var pb = new Dictionary<string, object>();
                foreach (var kv in ui.CollectLayoutBounds()) pb[kv.Key] = R6V(ui.SafeToScreen(kv.Value.center));
                rep["placementBounds"] = pb;
                Vector2 chipC;
                if (ui.placement.TryGetChipCenterSafe("continuous", out chipC))
                {
                    ClickSafe("r6-probe-cont", chipC);
                    yield return WaitReal(0.35f);
                    var pb2 = new Dictionary<string, object>();
                    foreach (var kv in ui.CollectLayoutBounds()) pb2[kv.Key] = R6V(ui.SafeToScreen(kv.Value.center));
                    rep["placementBoundsContinuous"] = pb2;
                    if (ui.placement.TryGetChipCenterSafe("exit", out chipC))
                    {
                        ClickSafe("r6-probe-exit", chipC);
                        yield return WaitReal(0.45f);
                    }
                }
                if (ui.placement.CurrentMode != R5PlacementUi.Mode.None) { yield return R6CancelPlacementUi(); }
                else if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.3f); }
            }
            // Detail layout bounds (legacy view via direct show; no data mutations).
            ui.detail.Show(0);
            yield return WaitReal(0.35f);
            var db = new Dictionary<string, object>();
            foreach (var kv in ui.CollectLayoutBounds()) db[kv.Key] = R6V(ui.SafeToScreen(kv.Value.center));
            rep["detailBounds"] = db;
            ui.detail.Close();
            yield return WaitReal(0.25f);
            R6Write("freebuild_probe.json", rep);
        }

        private static int R6OrientState(BuildingInstance inst)
        {
            if (inst == null) return -1;
            R56Storefront store = inst.GetComponent<R56Storefront>();
            if (store != null) return store.State;
            R55Orientable ori = inst.GetComponent<R55Orientable>();
            return ori != null ? ori.State : -1;
        }

        private IEnumerator R6TouchTap(int pointerId, Vector2 screenPos)
        {
            ui.touch.InjectDown(pointerId, screenPos);
            yield return null; yield return null;
            ui.touch.InjectUp(pointerId, screenPos);
            yield return WaitReal(0.38f);
        }

        private IEnumerator R6TouchCarry(int pointerId, Vector2 screenPos)
        {
            ui.touch.InjectDown(pointerId, screenPos);
            yield return null; yield return null;
            ui.touch.InjectMove(pointerId, screenPos + new Vector2(10f, 0f)); yield return null;
            ui.touch.InjectMove(pointerId, screenPos); yield return null; yield return WaitReal(0.22f);
            ui.touch.InjectUp(pointerId, screenPos);
            yield return WaitReal(0.25f);
        }

        private IEnumerator RunR6SkinSweep()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            string which = EconomyR3Mode.ArgValue("-r6sweep") ?? "all";
            Check("r6 sweep isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            yield return PrepareDay(9);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r6 sweep runtime", false); yield break; }
            R6SetFunds(r3.engine, 5000000);
            r3.SyncHud();
            yield return WaitReal(0.3f);
            Check("r6 sweep formal", EconomyR3Mode.Enabled && R5Data.R3 && R6Integration.TownActive,
                "r3=" + R5Data.R3 + " town=" + R6Integration.TownActive + " day=" + gm.day);
            ui.catalog.OpenAt(0, 3);
            yield return WaitReal(0.5f);
            yield return ShotWin("r6_catalog_day9_res.png");
            ui.catalog.OpenAt(1, 3);
            yield return WaitReal(0.5f);
            yield return ShotWin("r6_catalog_day9_com.png");
            ui.catalog.Close();
            yield return WaitReal(0.3f);
            var results = new List<object>();
            int total = 0, passed = 0;
            foreach (R6SkinCatalog.Def def in R6SkinCatalog.Defs)
            {
                if (which == "r59" && !def.id.StartsWith("r59_", StringComparison.Ordinal)) continue;
                if (which == "r60" && !def.id.StartsWith("r60_", StringComparison.Ordinal)) continue;
                for (int st = 0; st < 2; st++)
                {
                    var r = new Dictionary<string, object>
                    {
                        ["id"] = def.id, ["base"] = def.baseId, ["rotate"] = st == 1,
                    };
                    yield return R6SweepState(def.id, st == 1, 200 + total, r);
                    bool ok = r.ContainsKey("ok") && r["ok"] is bool && (bool)r["ok"];
                    total++;
                    if (ok) passed++;
                    Check("r6 sweep " + def.id + " o" + st, ok, ok ? "" : ER3Json.Write(r, false));
                    results.Add(r);
                }
            }
            int expect = which == "all" ? 64 : 32;
            Check("r6 sweep all states", total == expect && passed == total, "which=" + which + " pass=" + passed + "/" + total);
            R6Write("r6_sweep_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r6-skin-sweep-1", ["which"] = which, ["total"] = total, ["passed"] = passed, ["states"] = results,
            });
        }

        private IEnumerator R6SweepState(string skinId, bool rotate, int pointerId, Dictionary<string, object> r)
        {
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            ER3Building f = e.fountain;
            BuildingData data = R5Data.DataFor(skinId, false);
            string baseId;
            R6SkinCatalog.TryBaseId(skinId, out baseId);
            Vector2 fingerOff = new Vector2(0f, 0.085f * Screen.height);
            yield return PrepareDay(9);
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.25f); }
            yield return R6CancelPlacementUi();
            yield return R6OpenCatalog();
            yield return F9GotoCard(skinId, false);
            r["card"] = f9CardOk;
            if (!f9CardOk) { r["ok"] = false; yield break; }
            Vector2 cardC;
            ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cardC);
            ClickSafe("sweep-card-" + skinId, cardC);
            yield return WaitReal(0.5f);
            bool sel = ui.placement.CurrentMode == R5PlacementUi.Mode.Place && ui.bm.SelectedBuilding != null
                && ui.bm.SelectedBuilding.name == skinId;
            r["select"] = sel;
            if (!sel) { r["ok"] = false; yield return R6CancelPlacementUi(); yield break; }
            if (rotate)
            {
                Vector2 rc;
                if (ui.placement.TryGetChipCenterSafe("rotate", out rc)) { ClickSafe("sweep-rotate-" + skinId, rc); yield return WaitReal(0.3f); }
            }
            Vector2Int interior = FountainZone.InteriorCells[0];
            Vector2 fcell = CellPx(interior.x, interior.y);
            yield return R6TouchTap(pointerId, fcell - fingerOff);
            bool inv = ui.bm.HasPreview && !ui.bm.PreviewCanBuild && !string.IsNullOrEmpty(ui.placement.ReasonText)
                && !ui.placement.ConfirmInteractable;
            r["invalid"] = inv;
            int px, py;
            BuildingData fd = FindValidCellUiFree(skinId, f.x, f.y, false, fingerOff, out px, out py);
            r["cell"] = px + "," + py;
            if (fd == null || px < 0) { r["ok"] = false; yield return R6CancelPlacementUi(); yield break; }
            double fundsBefore = R5Data.Funds();
            float t0 = Time.unscaledTime;
            yield return R6TouchTap(pointerId, CellPx(px, py) - fingerOff);
            bool prev = ui.bm.HasPreview && ui.bm.PreviewCell.x == px && ui.bm.PreviewCell.y == py && ui.bm.PreviewCanBuild;
            r["preview"] = prev;
            if (!prev)
            {
                r["reason"] = ui.bm.PreviewDenyReason + "/" + ui.placement.ReasonText;
                r["ok"] = false;
                yield return R6CancelPlacementUi();
                yield break;
            }
            yield return WaitReal(0.1f);
            yield return ShotWin("sweep_" + skinId + "_o" + (rotate ? 1 : 0) + "_preview.png");
            int countBefore = e.buildings.Count;
            Vector2 conf;
            bool gotConf = BoundsCenter("placement.confirm", out conf);
            if (gotConf) ClickSafe("sweep-confirm-" + skinId, conf);
            yield return WaitReal(0.6f);
            double elapsed = Time.unscaledTime - t0;
            ER3Building placed = e.buildings.Count == countBefore + 1 ? e.buildings[e.buildings.Count - 1] : null;
            int uidA = placed != null ? placed.uid : -1;
            BuildingInstance instA = uidA > 0 ? r3.InstanceForUid(uidA) : null;
            double unitCost = R5Data.UnitCost(data);
            bool placeOk = gotConf && placed != null && placed.bid == baseId && r3.SkinIdForUid(uidA) == skinId
                && instA != null && instA.GetBuildingData() != null && instA.GetBuildingData().name == skinId;
            bool chargeOk = placeOk && Math.Abs((R5Data.Funds() - fundsBefore) + unitCost) <= FundsTol(elapsed);
            int stateA = R6OrientState(instA);
            bool orientOk = placeOk && stateA == (rotate ? 1 : 0);
            r["place"] = placeOk; r["charge"] = chargeOk; r["orient"] = orientOk; r["stateA"] = stateA;
            if (!placeOk) { r["ok"] = false; yield return R6CancelPlacementUi(); yield break; }
            // Screenshot only: show the finished watercolor sprite, not the scaffold stage.
            if (placed != null && placed.state == 0)
            {
                placed.state = 1;
                e.dirty = true;
                e.EnsureComputed();
                r3.SyncAllVisuals();
                yield return WaitReal(0.35f);
            }
            yield return ShotWin("sweep_" + skinId + "_o" + (rotate ? 1 : 0) + "_placed.png");
            yield return WaitReal(0.2f);
            yield return R6OpenCatalog();
            yield return F9GotoCard(skinId, false);
            if (f9CardOk)
            {
                ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cardC);
                ClickSafe("sweep-card2-" + skinId, cardC);
                yield return WaitReal(0.5f);
            }
            Vector2 chipC;
            bool chipOk = ui.placement.TryGetChipCenterSafe("continuous", out chipC);
            if (chipOk) { ClickSafe("sweep-cont-" + skinId, chipC); yield return WaitReal(0.25f); }
            bool contOn = chipOk && ui.placement.Continuous;
            int cx, cy;
            BuildingData cd = FindValidCellUiFree(skinId, f.x + 4, f.y + 4, false, fingerOff, out cx, out cy);
            int contBefore = e.buildings.Count;
            if (cd != null && cx >= 0)
            {
                yield return R6TouchTap(pointerId, CellPx(cx, cy) - fingerOff);
                if (ui.bm.HasPreview && ui.bm.PreviewCanBuild && BoundsCenter("placement.confirm", out conf))
                {
                    ClickSafe("sweep-cont-confirm-" + skinId, conf);
                    yield return WaitReal(0.55f);
                }
            }
            ER3Building placedB = e.buildings.Count == contBefore + 1 ? e.buildings[e.buildings.Count - 1] : null;
            int uidB = placedB != null ? placedB.uid : -1;
            bool contOk = contOn && placedB != null && r3.SkinIdForUid(uidB) == skinId
                && gm.CurrentState == GameState.Building && ui.placement.CurrentMode == R5PlacementUi.Mode.Place && ui.placement.Continuous;
            r["continuous"] = contOk;
            Vector2 exitC;
            if (ui.placement.TryGetChipCenterSafe("exit", out exitC)) { ClickSafe("sweep-exit-" + skinId, exitC); yield return WaitReal(0.5f); }
            bool exitOk = gm.CurrentState == GameState.Normal && ui.catalog.IsOpen;
            r["exit"] = exitOk;
            if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.3f); }
            bool demBOk = false;
            if (uidB > 0)
            {
                BuildingInstance instB = r3.InstanceForUid(uidB);
                if (instB != null)
                {
                    ui.OpenDetailFor(instB);
                    yield return WaitReal(0.5f);
                    Vector2 dc;
                    if (BoundsCenter("detail.demolish", out dc)) { ClickSafe("sweep-demB-" + skinId, dc); yield return WaitReal(0.4f); }
                    Vector2 okc;
                    if (ui.placement.TryGetModalCenterSafe(true, out okc)) { ClickSafe("sweep-demB-ok-" + skinId, okc); yield return WaitReal(0.55f); }
                    demBOk = !e.by_uid.ContainsKey(uidB) && r3.InstanceForUid(uidB) == null;
                }
            }
            r["demolishB"] = demBOk;
            bool moveOk = false;
            if (uidA > 0 && instA != null)
            {
                ui.OpenDetailFor(instA);
                yield return WaitReal(0.5f);
                Vector2 mv;
                for (int k = 0; k < 8 && !ui.bm.IsInMoveMode; k++)
                {
                    if (BoundsCenter("detail.move", out mv)) ClickSafe("sweep-move-" + skinId, mv);
                    yield return WaitReal(0.45f);
                }
                ER3Building mb;
                e.by_uid.TryGetValue(uidA, out mb);
                if (ui.bm.IsInMoveMode && mb != null)
                {
                    int tx = -1, ty = -1, bestD = int.MaxValue;
                    for (int rr = 2; rr <= 14 && tx < 0; rr++)
                        for (int dy = -rr; dy <= rr; dy++)
                            for (int dx = -rr; dx <= rr; dx++)
                            {
                                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != rr) continue;
                                int x = mb.x + dx, y = mb.y + dy;
                                if (x == mb.x && y == mb.y) continue;
                                if (!r3.CanMoveTo(instA, x, y)) continue;
                                if (ui.touch.IsOverUi(CellPx(x, y))) continue;
                                int d = dx * dx + dy * dy;
                                if (d < bestD) { bestD = d; tx = x; ty = y; }
                            }
                    if (tx >= 0)
                    {
                        double fm = R5Data.Funds();
                        yield return R6TouchCarry(pointerId, CellPx(tx, ty));
                        bool carry = ui.bm.CarriedTarget.x == tx && ui.bm.CarriedTarget.y == ty && ui.bm.PreviewCanBuild;
                        if (carry && BoundsCenter("placement.confirm", out conf))
                        {
                            ClickSafe("sweep-move-confirm-" + skinId, conf);
                            yield return WaitReal(0.55f);
                        }
                        ER3Building ma;
                        bool has = e.by_uid.TryGetValue(uidA, out ma);
                        BuildingInstance instM = r3.InstanceForUid(uidA);
                        int stateM = R6OrientState(instM);
                        moveOk = carry && has && ma.x == tx && ma.y == ty && instM == instA
                            && r3.SkinIdForUid(uidA) == skinId && stateM == (rotate ? 1 : 0)
                            && Math.Abs(R5Data.Funds() - fm) <= FundsTol(1.5);
                        r["moveTo"] = tx + "," + ty;
                        if (ui.bm.IsInMoveMode || ui.bm.IsCarrying) { ui.bm.ExternalCancelCarry(); yield return WaitReal(0.3f); }
                    }
                }
            }
            r["move"] = moveOk;
            bool demAOk = false;
            if (uidA > 0 && r3.InstanceForUid(uidA) != null)
            {
                BuildingInstance instM2 = r3.InstanceForUid(uidA);
                ui.OpenDetailFor(instM2);
                yield return WaitReal(0.5f);
                Vector2 dc;
                if (BoundsCenter("detail.demolish", out dc)) { ClickSafe("sweep-demA-" + skinId, dc); yield return WaitReal(0.4f); }
                int refund = ui.placement.DemolishRefund;
                double fb = R5Data.Funds();
                float td = Time.unscaledTime;
                Vector2 okc;
                if (ui.placement.TryGetModalCenterSafe(true, out okc)) { ClickSafe("sweep-demA-ok-" + skinId, okc); yield return WaitReal(0.55f); }
                double el = Time.unscaledTime - td;
                demAOk = !e.by_uid.ContainsKey(uidA) && r3.InstanceForUid(uidA) == null
                    && refund > 0 && Math.Abs((R5Data.Funds() - fb) - refund) <= FundsTol(el);
            }
            r["demolishA"] = demAOk;
            r["ok"] = inv && prev && placeOk && chargeOk && orientOk && contOk && exitOk && demBOk && moveOk && demAOk;
        }

        private static Dictionary<string, object> R6PerfStats(List<double> raw)
        {
            var sorted = new List<double>(raw);
            sorted.Sort();
            double sum = 0;
            foreach (double v in raw) sum += v;
            Func<double, double> pct = p => sorted.Count == 0 ? 0.0 : sorted[Math.Min(sorted.Count - 1, Math.Max(0, (int)Math.Ceiling(p * sorted.Count) - 1))];
            int over33 = 0, over50 = 0, clusters = 0;
            bool inCluster = false;
            foreach (double v in raw)
            {
                if (v > 33.0) over33++;
                if (v > 50.0)
                {
                    over50++;
                    if (!inCluster) { clusters++; inCluster = true; }
                }
                else inCluster = false;
            }
            return new Dictionary<string, object>
            {
                ["frames"] = raw.Count, ["avg"] = Math.Round(sorted.Count > 0 ? sum / raw.Count : 0.0, 3),
                ["p50"] = Math.Round(pct(0.50), 3), ["p95"] = Math.Round(pct(0.95), 3), ["p99"] = Math.Round(pct(0.99), 3),
                ["max"] = Math.Round(sorted.Count > 0 ? sorted[sorted.Count - 1] : 0.0, 3),
                ["over33ms"] = over33, ["over50ms"] = over50, ["stutterClusters"] = clusters,
            };
        }

        private IEnumerator RunR6Perf()
        {
            float tStart = Time.realtimeSinceStartup;
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.6f);
            string name = EconomyR3Mode.ArgValue("-r6perfname") ?? "layout";
            BuildManager bm = BuildManager.Instance;
            List<BuildingSaveData> placed = bm != null ? bm.GetPlacedBuildingsSaveData() : new List<BuildingSaveData>();
            Check("r6 perf freebuild active", FreeBuildMode.Active && ui != null && ui.Active && placed.Count > 0,
                "free=" + FreeBuildMode.Active + " placed=" + placed.Count + " name=" + name);
            GridSystem grid = bm != null ? bm.GetGrid() : null;
            if (grid != null && placed.Count > 0 && cam != null)
            {
                float xmin = 1e9f, xmax = -1e9f, ymin = 1e9f, ymax = -1e9f;
                foreach (BuildingSaveData b in placed)
                {
                    BuildingData bd = R5Data.DataFor(b.buildingName, false);
                    int bw = bd != null ? bd.width : 4, bh = bd != null ? bd.height : 4;
                    Vector3[] pts =
                    {
                        grid.GetWorldPosition(b.gridX, b.gridY), grid.GetWorldPosition(b.gridX + bw, b.gridY),
                        grid.GetWorldPosition(b.gridX + bw, b.gridY + bh), grid.GetWorldPosition(b.gridX, b.gridY + bh),
                    };
                    foreach (Vector3 p in pts)
                    {
                        if (p.x < xmin) xmin = p.x;
                        if (p.x > xmax) xmax = p.x;
                        if (p.y < ymin) ymin = p.y;
                        if (p.y > ymax) ymax = p.y;
                    }
                }
                float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
                float ymaxE = ymax + 1.2f;
                float cx = (xmin + xmax) * 0.5f, cy = (ymin + ymaxE) * 0.5f;
                float ortho = Mathf.Max((xmax - xmin) * 0.5f / aspect, (ymaxE - ymin) * 0.5f) * 1.06f;
                cam.orthographic = true;
                cam.transform.position = new Vector3(cx, cy, -10f);
                cam.orthographicSize = Mathf.Max(0.5f, ortho);
            }
            yield return WaitReal(0.5f);
            yield return ShotWin("perf_layout_" + name + ".png");
            for (int i = 0; i < 10; i++) yield return new WaitForEndOfFrame();
            int vsync = QualitySettings.vSyncCount;
            var s1 = new List<double>();
            var sw = new System.Diagnostics.Stopwatch();
            int gc0a = GC.CollectionCount(0), gc1a = GC.CollectionCount(1), gc2a = GC.CollectionCount(2);
            long draw = -1;
            Unity.Profiling.ProfilerRecorder drawRec = default;
            try { drawRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count"); } catch (Exception) { }
            for (int i = 0; i < 240; i++)
            {
                sw.Restart();
                yield return new WaitForEndOfFrame();
                sw.Stop();
                s1.Add(sw.Elapsed.TotalMilliseconds);
                if (drawRec.Valid) draw = drawRec.LastValue;
            }
            if (drawRec.Valid) drawRec.Dispose();
            int gc0b = GC.CollectionCount(0), gc1b = GC.CollectionCount(1), gc2b = GC.CollectionCount(2);
            long memMono = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            long memAlloc = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            long memRes = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            for (int i = 0; i < 10; i++) yield return new WaitForEndOfFrame();
            var s2 = new List<double>();
            int gc0c = GC.CollectionCount(0);
            for (int i = 0; i < 240; i++)
            {
                sw.Restart();
                yield return new WaitForEndOfFrame();
                sw.Stop();
                s2.Add(sw.Elapsed.TotalMilliseconds);
            }
            int gc0d = GC.CollectionCount(0);
            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = -1;
            var openMs = new List<double>();
            for (int k = 0; k < 5; k++)
            {
                if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.15f); }
                Vector2 bc;
                if (!BoundsCenter("action.build", out bc)) break;
                float t0 = Time.realtimeSinceStartup;
                ClickSafe("perf-build-" + k, bc);
                while (!ui.catalog.IsOpen && Time.realtimeSinceStartup - t0 < 2f) yield return null;
                openMs.Add(Math.Round((Time.realtimeSinceStartup - t0) * 1000.0, 3));
                yield return WaitReal(0.12f);
            }
            if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.15f); }
            var readMs = new List<double>();
            for (int k = 0; k < 10; k++)
            {
                sw.Restart();
                SaveManager.LoadFreeBuildLayout();
                sw.Stop();
                readMs.Add(Math.Round(sw.Elapsed.TotalMilliseconds, 3));
            }
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r6-perf-1", ["name"] = name, ["width"] = Screen.width, ["height"] = Screen.height,
                ["placed"] = placed.Count, ["ortho"] = cam != null ? Math.Round(cam.orthographicSize, 4) : 0.0,
                ["camX"] = cam != null ? Math.Round(cam.transform.position.x, 4) : 0.0,
                ["camY"] = cam != null ? Math.Round(cam.transform.position.y, 4) : 0.0,
                ["vSync"] = vsync, ["drawCalls"] = draw,
                ["vsyncPass"] = R6PerfStats(s1), ["uncappedPass"] = R6PerfStats(s2),
                ["gcGen0"] = gc0b - gc0a, ["gcGen1"] = gc1b - gc1a, ["gcGen2"] = gc2b - gc2a, ["uncappedGcGen0"] = gc0d - gc0c,
                ["monoUsedMB"] = Math.Round(memMono / 1048576.0, 2), ["totalAllocatedMB"] = Math.Round(memAlloc / 1048576.0, 2),
                ["totalReservedMB"] = Math.Round(memRes / 1048576.0, 2),
                ["catalogOpenMs"] = openMs, ["saveReadMs"] = readMs,
                ["activeAtMs"] = Math.Round((Time.realtimeSinceStartup - tStart) * 1000.0, 1),
            };
            R6Write("r6_perf_report.json", rep);
            var vs = (Dictionary<string, object>)rep["vsyncPass"];
            var un = (Dictionary<string, object>)rep["uncappedPass"];
            Check("r6 perf report " + name, placed.Count > 0, "placed=" + placed.Count + " avgVsync=" + vs["avg"] + " avgUncapped=" + un["avg"] + " draw=" + draw);
        }

        private IEnumerator RunR6DayCycle()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.5f);
            if (ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            GameManager gm = GameManager.Instance;
            int d0 = gm.day;
            yield return ShotWin("daycycle_before.png");
            Vector2 speedLocal;
            TopButtonLocal(1, out speedLocal);
            for (int i = 0; i < 4 && ui.SpeedIndex < 2; i++) { ClickSafe("daycycle-speed", speedLocal); yield return WaitReal(0.25f); }
            Check("r6 daycycle speed3x", ui.SpeedIndex == 2 && Mathf.Approximately(Time.timeScale, 3f), "idx=" + ui.SpeedIndex + " ts=" + Time.timeScale);
            float t0 = Time.realtimeSinceStartup;
            bool changed = false;
            while (Time.realtimeSinceStartup - t0 < 110f)
            {
                if (gm.day > d0 && gm.CurrentState == GameState.Normal && EconomyR3Runtime.Instance.engine.day == d0 + 1)
                {
                    changed = true;
                    break;
                }
                yield return null;
            }
            yield return WaitReal(0.25f);
            yield return ShotWin("daycycle_after.png");
            Check("r6 daycycle advanced", changed && gm.day == d0 + 1 && EconomyR3Runtime.Instance.engine.day == d0 + 1,
                "d0=" + d0 + " gm=" + gm.day + " eng=" + EconomyR3Runtime.Instance.engine.day + " sec=" + (Time.realtimeSinceStartup - t0).ToString("0.0"));
            if (ui.dayIntro.Visible) { yield return WaitReal(0.3f); yield return ShotWin("daycycle_intro.png"); ui.dayIntro.Skip(); yield return WaitReal(0.3f); }
            gm.SaveGameState();
            yield return null;
            bool has = SaveManager.HasSaveData() && File.Exists(SaveManager.GetSaveFilePath());
            SaveData sd = SaveManager.LoadGame();
            Check("r6 daycycle saved next day", has && sd != null && sd.day == d0 + 1, "has=" + has + " day=" + (sd != null ? sd.day : -1));
            if (ui.SpeedIndex != 0) { ClickSafe("daycycle-speed-reset", speedLocal); yield return WaitReal(0.2f); }
            R6Write("r6_daycycle_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r6-daycycle-1", ["fromDay"] = d0, ["toDay"] = gm.day,
                ["seconds"] = Math.Round((double)(Time.realtimeSinceStartup - t0), 2), ["saveDay"] = sd != null ? sd.day : -1,
            });
        }

        private IEnumerator RunR6FreeBuildCheck()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.5f);
            Check("r6 freebuild isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            Check("r6 freebuild active", FreeBuildMode.Active && !R5Data.R3 && R6Integration.TownActive && R6Integration.DefaultFreeBuild,
                "free=" + FreeBuildMode.Active + " r3=" + R5Data.R3 + " town=" + R6Integration.TownActive + " default=" + R6Integration.DefaultFreeBuild);
            Check("r6 freebuild town style", R57RoadStyle.RuntimeActive && R59LabRuntime.InjectedCount > 0,
                "r57=" + R57RoadStyle.RuntimeActive + " injected=" + R59LabRuntime.InjectedCount);
            FreeBuildLayout file = SaveManager.LoadFreeBuildLayout();
            List<BuildingSaveData> live = BuildManager.Instance != null ? BuildManager.Instance.GetPlacedBuildingsSaveData() : new List<BuildingSaveData>();
            int fileCount = file != null && file.buildings != null ? file.buildings.Count : -1;
            Check("r6 freebuild layout count", fileCount > 0 && live.Count == fileCount, "file=" + fileCount + " live=" + live.Count);
            int mismatch = 0, orient = 0, orientBad = 0, spriteBad = 0;
            var rows = new List<object>();
            if (file != null && file.buildings != null)
            {
                for (int i = 0; i < file.buildings.Count; i++)
                {
                    BuildingSaveData f = file.buildings[i];
                    BuildingSaveData found = null;
                    for (int j = 0; j < live.Count; j++)
                        if (live[j].buildingName == f.buildingName && live[j].gridX == f.gridX && live[j].gridY == f.gridY) { found = live[j]; break; }
                    if (found == null) { mismatch++; continue; }
                    if (found.rotation != f.rotation) mismatch++;
                    BuildingInstance inst = null;
                    GridSystem grid = BuildManager.Instance.GetGrid();
                    Vector3 wantPos = grid != null ? grid.GetWorldPosition(f.gridX, f.gridY) : Vector3.zero;
                    foreach (BuildingInstance bi in FindObjectsOfType<BuildingInstance>())
                    {
                        if (bi == null || bi.GetBuildingData() == null || bi.GetBuildingData().name != f.buildingName) continue;
                        if ((bi.transform.position - wantPos).sqrMagnitude > 0.01f) continue;
                        inst = bi; break;
                    }
                    if (inst != null)
                    {
                        SpriteRenderer sr = inst.GetComponentInChildren<SpriteRenderer>();
                        if (sr == null || sr.sprite == null) spriteBad++;
                        R56Storefront store = inst.GetComponent<R56Storefront>();
                        if (store != null)
                        {
                            orient++;
                            bool wantState = f.rotation == 1;
                            if (store.State != (wantState ? 1 : 0)) orientBad++;
                        }
                        else
                        {
                            R55Orientable ori = inst.GetComponent<R55Orientable>();
                            if (ori != null) { orient++; if ((ori.State == 1) != (f.rotation == 1)) orientBad++; }
                        }
                    }
                    if (rows.Count < 12)
                        rows.Add(new Dictionary<string, object>
                        {
                            ["name"] = f.buildingName, ["x"] = f.gridX, ["y"] = f.gridY, ["rotation"] = f.rotation,
                            ["found"] = found != null, ["inst"] = inst != null,
                            ["orientState"] = inst != null && inst.GetComponent<R56Storefront>() != null ? inst.GetComponent<R56Storefront>().State : -1,
                        });
                }
            }
            Check("r6 freebuild layout rows match", mismatch == 0 && live.Count == fileCount, "mismatch=" + mismatch);
            Check("r6 freebuild orientation restored", orientBad == 0, "checked=" + orient + " bad=" + orientBad);
            Check("r6 freebuild sprites present", spriteBad == 0, "bad=" + spriteBad);
            if (file != null && file.buildings != null && file.buildings.Count > 0 && cam != null && BuildManager.Instance != null)
            {
                GridSystem fgrid = BuildManager.Instance.GetGrid();
                float xmin = 1e9f, xmax = -1e9f, ymin = 1e9f, ymax = -1e9f;
                foreach (BuildingSaveData b in file.buildings)
                {
                    BuildingData bd = R5Data.DataFor(b.buildingName, false);
                    int bw = bd != null ? bd.width : 4, bh = bd != null ? bd.height : 4;
                    Vector3[] pts =
                    {
                        fgrid.GetWorldPosition(b.gridX, b.gridY), fgrid.GetWorldPosition(b.gridX + bw, b.gridY),
                        fgrid.GetWorldPosition(b.gridX + bw, b.gridY + bh), fgrid.GetWorldPosition(b.gridX, b.gridY + bh),
                    };
                    foreach (Vector3 p in pts)
                    {
                        if (p.x < xmin) xmin = p.x;
                        if (p.x > xmax) xmax = p.x;
                        if (p.y < ymin) ymin = p.y;
                        if (p.y > ymax) ymax = p.y;
                    }
                }
                float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
                float ymaxE = ymax + 1.2f;
                cam.orthographic = true;
                cam.transform.position = new Vector3((xmin + xmax) * 0.5f, (ymin + ymaxE) * 0.5f, -10f);
                cam.orthographicSize = Mathf.Max(0.5f, Mathf.Max((xmax - xmin) * 0.5f / aspect, (ymaxE - ymin) * 0.5f) * 1.06f);
                yield return WaitReal(0.4f);
                yield return ShotWin("r6_freebuild_loaded.png");
            }
            R6Write("r6_freebuild_check_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r6-freebuild-check-1", ["fileCount"] = fileCount, ["liveCount"] = live.Count,
                ["mismatch"] = mismatch, ["orientChecked"] = orient, ["orientBad"] = orientBad, ["spriteBad"] = spriteBad,
                ["rows"] = rows,
            });
        }
    }
}
