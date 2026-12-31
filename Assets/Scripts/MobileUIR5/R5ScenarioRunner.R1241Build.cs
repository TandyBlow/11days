using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.4.1 验收：摆放预览 (#6) 与三秒施工尘雾 (#7)
    public partial class R5ScenarioRunner
    {
        private int r1241BuildPlacedUid = -1;
        private string r1241BuildPlaceDiag = "";
        private int r1241BuildSamples, r1241BuildLagFrames, r1241BuildBoxErr, r1241BuildConfirmErr, r1241BuildTextLeak, r1241BuildNoFill;
        private float r1241BuildMaxGhost, r1241BuildMaxBox, r1241BuildMaxConfirm;
        private string r1241BuildDiag = "";

        private void R1241BuildResetSync()
        {
            r1241BuildSamples = 0; r1241BuildLagFrames = 0; r1241BuildBoxErr = 0; r1241BuildConfirmErr = 0;
            r1241BuildTextLeak = 0; r1241BuildNoFill = 0; r1241BuildMaxGhost = 0f; r1241BuildMaxBox = 0f; r1241BuildMaxConfirm = 0f;
            r1241BuildDiag = "";
        }

        private static bool R1241BuildRoadAdj(ER3Engine e, int x, int y, int w, int h)
        {
            if (e == null) return false;
            for (int i = 0; i < w; i++) if (e.RoadRootAt(x + i, y - 1) || e.RoadRootAt(x + i, y + h)) return true;
            for (int j = 0; j < h; j++) if (e.RoadRootAt(x - 1, y + j) || e.RoadRootAt(x + w, y + j)) return true;
            return false;
        }

        // 取预览填充四边形（半透明彩色）与红/绿状态
        private bool R1241BuildOverlay(out Vector2 quadCenter, out bool foundFill, out bool okFill, out bool redFill, out int fills, out int verts)
        {
            quadCenter = Vector2.zero; foundFill = false; okFill = false; redFill = false; fills = 0; verts = 0;
            if (ui == null || ui.overlay == null) return false;
            object sm = R1236Field(ui.overlay, "staticMesh");
            List<Vector3> vs = R1236Field(sm, "verts") as List<Vector3>;
            List<Color32> cs = R1236Field(sm, "cols") as List<Color32>;
            if (vs == null || cs == null || vs.Count != cs.Count) return false;
            verts = vs.Count;
            R5MeshGraphic graphic = sm as R5MeshGraphic;
            for (int i = 0; i + 3 < vs.Count; i++)
            {
                Color32 c = cs[i];
                if (cs[i + 1].r != c.r || cs[i + 1].g != c.g || cs[i + 1].b != c.b || cs[i + 1].a != c.a) continue;
                if (cs[i + 2].r != c.r || cs[i + 2].g != c.g || cs[i + 2].b != c.b || cs[i + 2].a != c.a) continue;
                if (cs[i + 3].r != c.r || cs[i + 3].g != c.g || cs[i + 3].b != c.b || cs[i + 3].a != c.a) continue;
                if (c.a < 58 || c.a > 74) continue;
                int mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                if (mx - mn < 30) continue;
                Vector2 centerLocal = ((Vector2)vs[i] + (Vector2)vs[i + 1] + (Vector2)vs[i + 2] + (Vector2)vs[i + 3]) * 0.25f;
                fills++;
                if (c.g > c.r + 10 || (c.r > 190 && c.g > 150 && c.b < 150)) okFill = true;
                if (c.r > 190 && c.g < 145 && c.b < 140) redFill = true;
                if (!foundFill || graphic == null)
                {
                    Vector2 ctr = centerLocal;
                    if (graphic != null)
                    {
                        Vector3 wpt = graphic.transform.TransformPoint(new Vector3(centerLocal.x, centerLocal.y, 0f));
                        if (!ui.WorldToSafe(wpt, out ctr)) ctr = centerLocal;
                    }
                    quadCenter = ctr;
                    foundFill = true;
                }
                i += 3;
            }
            return verts > 0;
        }

        private bool R1241BuildFootCenterSafe(GridSystem g, Camera c, Vector2Int cell, Vector2Int fp, out Vector2 safe)
        {
            safe = Vector2.zero;
            if (g == null || c == null || ui == null) return false;
            Vector3 p0 = g.GetWorldPosition(cell.x, cell.y);
            Vector3 ex = g.GetWorldPosition(cell.x + 1, cell.y) - p0;
            Vector3 ey = g.GetWorldPosition(cell.x, cell.y + 1) - p0;
            Vector3 fc = p0 + ex * (fp.x * 0.5f) + ey * (fp.y * 0.5f);
            return ui.ScreenToSafe(c.WorldToScreenPoint(fc), out safe);
        }

        private bool R1241BuildConfirmExpected(GridSystem g, Camera c, Vector2Int cell, Vector2Int fp, out Vector2 safe)
        {
            safe = Vector2.zero;
            if (g == null || c == null || ui == null) return false;
            Vector3 p0 = g.GetWorldPosition(cell.x, cell.y);
            Vector3 ex = g.GetWorldPosition(cell.x + 1, cell.y) - p0;
            Vector3 ey = g.GetWorldPosition(cell.x, cell.y + 1) - p0;
            Vector3 w0 = p0, w1 = p0 + ex * fp.x, w2 = p0 + ex * fp.x + ey * fp.y, w3 = p0 + ey * fp.y;
            Vector2 l0, l1, l2, l3;
            if (!ui.ScreenToSafe(c.WorldToScreenPoint(w0), out l0) || !ui.ScreenToSafe(c.WorldToScreenPoint(w1), out l1)
                || !ui.ScreenToSafe(c.WorldToScreenPoint(w2), out l2) || !ui.ScreenToSafe(c.WorldToScreenPoint(w3), out l3)) return false;
            float meanX = (l0.x + l1.x + l2.x + l3.x) * 0.25f;
            float maxY = Mathf.Max(Mathf.Max(l0.y, l1.y), Mathf.Max(l2.y, l3.y));
            float u = ui.Meta.u;
            float hit = R123PlacementConfig.ActionHitDiameter * u;
            float spread = R123PlacementConfig.ActionSpread * u;
            float above = (R123PlacementConfig.ActionAboveGap + R123PlacementConfig.ActionHitDiameter * 0.5f) * u;
            float half = hit * 0.5f;
            float margin = R123PlacementConfig.SafeClampMargin * u;
            float x = Mathf.Clamp(meanX + spread, half + margin, ui.Meta.W - half - margin);
            float y = Mathf.Clamp(maxY + above, half + margin, ui.Meta.H - half - margin);
            safe = new Vector2(x, y);
            return true;
        }

        private bool R1241BuildChipActive(R5PlacementUi pl, string field)
        {
            object chip = R1236Field(pl, field);
            RectTransform rt = R1236Field(chip, "root") as RectTransform;
            return rt != null && rt.gameObject.activeSelf;
        }

        private string R1241BuildChipText(R5PlacementUi pl, string field)
        {
            object chip = R1236Field(pl, field);
            TextMeshProUGUI lbl = R1236Field(chip, "label") as TextMeshProUGUI;
            return lbl != null ? (lbl.text ?? "") : "";
        }

        private void R1241BuildSnap(string caseName, List<string> rows)
        {
            if (ui == null) ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            Camera c = cam;
            var inv = CultureInfo.InvariantCulture;
            BuildManager bm = ui != null ? ui.bm : null;
            GridSystem g = ui != null ? ui.Grid : null;
            R5PlacementUi pl = ui != null ? ui.placement : null;
            Vector2Int centerCell = new Vector2Int(-999, -999);
            bool gotCenter = bm != null && c != null && bm.TryGetCenterPlacementCell(ui.SafeViewportCenterScreen(), out centerCell);
            Vector2Int prevCell = bm != null ? bm.PreviewCell : centerCell;
            Vector2Int fp = bm != null ? bm.PreviewFootprint : Vector2Int.one;
            GameObject pv = R1236Field(bm, "previewObject") as GameObject;
            Vector3 gs = pv != null && c != null ? c.WorldToScreenPoint(pv.transform.position) : Vector3.zero;
            Vector3 ge = g != null && c != null && gotCenter ? c.WorldToScreenPoint(g.GetWorldPosition(centerCell.x, centerCell.y)) : Vector3.zero;
            float gdx = pv != null && c != null ? gs.x - ge.x : 999f;
            float gdy = pv != null && c != null ? gs.y - ge.y : 999f;
            float gdist = pv != null && c != null ? Mathf.Sqrt(gdx * gdx + gdy * gdy) : 999f;
            Vector2 qc; bool foundFill, okFill, redFill; int fillsN, vertsN;
            R1241BuildOverlay(out qc, out foundFill, out okFill, out redFill, out fillsN, out vertsN);
            Vector2 expCenter;
            bool gotExp = R1241BuildFootCenterSafe(g, c, prevCell, fp, out expCenter);
            float boxDist = foundFill && gotExp ? Vector2.Distance(qc, expCenter) : 999f;
            Vector2 expConfirm;
            bool gotAnchor = R1241BuildConfirmExpected(g, c, prevCell, fp, out expConfirm);
            Vector2 actConfirm = Vector2.zero;
            bool hasAct = pl != null && pl.TryGetActionCenterSafe("confirm", out actConfirm);
            float confDist = hasAct && gotAnchor ? Vector2.Distance(actConfirm, expConfirm) : 999f;
            bool sameCell = gotCenter && centerCell == prevCell;
            bool boxOk = sameCell && boxDist <= 4.5f;
            bool confOk = hasAct && gotAnchor && confDist <= 2.8f;
            RectTransform labelRt = R1236Field(pl, "labelRt") as RectTransform;
            RectTransform reasonRt = R1236Field(pl, "reasonRt") as RectTransform;
            bool labelVis = labelRt != null && labelRt.gameObject.activeInHierarchy;
            bool reasonVis = reasonRt != null && reasonRt.gameObject.activeInHierarchy;
            bool chipVis = R1241BuildChipActive(pl, "chipHint");
            bool legal = bm != null && bm.PreviewCanBuild;
            rows.Add(Time.frameCount + "," + caseName + ","
                + (c != null ? c.transform.position.x.ToString("0.000", inv) : "0") + "," + (c != null ? c.transform.position.y.ToString("0.000", inv) : "0") + ","
                + centerCell.x + "x" + centerCell.y + "," + prevCell.x + "x" + prevCell.y + ","
                + gs.x.ToString("0.00", inv) + "," + gs.y.ToString("0.00", inv) + "," + ge.x.ToString("0.00", inv) + "," + ge.y.ToString("0.00", inv) + ","
                + gdx.ToString("0.00", inv) + "," + gdy.ToString("0.00", inv) + ","
                + (boxOk ? "1" : "0") + "," + (confOk ? "1" : "0") + "," + (legal ? "1" : "0") + ","
                + (labelVis ? "1" : "0") + "," + (chipVis ? "1" : "0") + "," + (reasonVis ? "1" : "0"));
            r1241BuildSamples++;
            if (!sameCell || gdist > 1.5f) r1241BuildLagFrames++;
            if (!boxOk) r1241BuildBoxErr++;
            if (!confOk) r1241BuildConfirmErr++;
            if (!foundFill) r1241BuildNoFill++;
            if (labelVis || reasonVis || chipVis) r1241BuildTextLeak++;
            if (gdist > r1241BuildMaxGhost) r1241BuildMaxGhost = gdist;
            if (boxDist < 900f && boxDist > r1241BuildMaxBox) r1241BuildMaxBox = boxDist;
            if (confDist < 900f && confDist > r1241BuildMaxConfirm) r1241BuildMaxConfirm = confDist;
            r1241BuildDiag = caseName + " cell=" + prevCell.x + "x" + prevCell.y + " center=" + centerCell.x + "x" + centerCell.y
                + " box=" + boxDist.ToString("0.00", inv) + " conf=" + confDist.ToString("0.00", inv) + " fills=" + fillsN + " verts=" + vertsN
                + " okFill=" + okFill + " red=" + redFill + " legal=" + legal + " label=" + labelVis + " chip=" + chipVis + " reason=" + reasonVis;
        }

        private IEnumerator R1241BuildDragSample(string caseName, Vector2 delta, int steps, List<string> rows)
        {
            Vector2 from = R123ViewportCenterPx();
            if (ui.touch.IsOverUi(from))
            {
                Vector2 bp;
                if (FindBlankPoint(out bp)) from = bp;
            }
            ui.touch.InjectMode = true;
            if (caseName == "drag") R1241BuildSnap(caseName + "_0", rows);
            ui.touch.InjectDown(76, from);
            yield return null;
            for (int i = 1; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(from, from + delta, (float)i / steps);
                ui.touch.InjectMove(76, p);
                yield return new WaitForEndOfFrame();
                R1241BuildSnap(caseName + "_" + i, rows);
            }
            ui.touch.InjectUp(76, from + delta);
            yield return null;
            yield return new WaitForEndOfFrame();
            R1241BuildSnap(caseName + "_up", rows);
        }

        private IEnumerator R1241BuildClickSpeed(int idx)
        {
            for (int i = 0; i < 5 && R5TimeControl.SpeedIndex != idx; i++)
            {
                Component sc = R1236Field(ui.topBar, "speedBtn") as Component;
                RectTransform srt = sc != null ? sc.transform as RectTransform : null;
                Rect sr = default(Rect);
                if (!ui.RectSafe(srt, out sr)) break;
                ClickPx("r1241-speed-" + idx, ui.SafeToScreen(sr.center));
                yield return WaitReal(0.16f);
            }
        }

        private void R1241BuildSpeed(int idx)
        {
            R5TimeControl.SetIndex(idx);
            if (ui != null && ui.topBar != null) ui.topBar.RefreshSpeedBadge();
        }

        // ======================= #6 摆放预览 =======================

        private IEnumerator RunR1241Placement()
        {
            Application.runInBackground = true;
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui = R5MobileUI.Instance;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.35f);
            Check("r1241 placement ready", ui != null && gm != null && e != null && e.manual && !PrologueBridge.TutorialActive && gm.CurrentState == GameState.Normal,
                "state=" + (gm != null ? gm.CurrentState.ToString() : "null") + " manual=" + (e != null && e.manual) + " tutorial=" + PrologueBridge.TutorialActive);
            if (ui == null || gm == null || e == null) yield break;
            ui.touch.InjectMode = true;
            CameraController cc = ui.CameraCtrl;
            float orthoStart = cc != null ? cc.ExternalOrthoSize : 0f;
            R1241BuildSpeed(1);
            yield return null;
            var inv = CultureInfo.InvariantCulture;
            var frameRows = new List<string> { "frame,case,cam_x,cam_y,center_cell,preview_cell,ghost_scr_x,ghost_scr_y,ghost_expected_x,ghost_expected_y,dx,dy,box_cell_ok,confirm_ok,legal,label_visible,chip_hint_visible,reason_visible" };
            var crossRows = new List<string> { "phase,confirm_clicked,placed,funds_before,funds_after,toast,retry_ok" };
            R1241BuildResetSync();

            // 1) 合法预览：隐藏文字、保留缓存，绿框与勾叉
            BuildingData stall = R5Data.DataFor("stall", false);
            Check("r1241 placement stall data", stall != null);
            if (stall == null) yield break;
            yield return R123StartCard("stall");
            Check("r1241 placement mode", ui.placement.CurrentMode == R5PlacementUi.Mode.Place && ui.bm.HasPreview && ui.bm.SelectedBuilding != null && ui.bm.SelectedBuilding.name == stall.name,
                "mode=" + ui.placement.CurrentMode + " sel=" + (ui.bm.SelectedBuilding != null ? ui.bm.SelectedBuilding.name : "null"));
            int px = -1, py = -1;
            bool farFromRoad = R123FindCell(stall, 0, false, out px, out py, (x, y) => !R1241BuildRoadAdj(e, x, y, stall.width, stall.height));
            bool foundCell = farFromRoad || R123FindCell(stall, 0, false, out px, out py);
            Check("r1241 placement valid cell", foundCell, px + "," + py + " farFromRoad=" + farFromRoad);
            if (!foundCell) yield break;
            yield return R123PanToCell(px, py, stall.width, stall.height, () => ui.bm.HasPreview && ui.bm.PreviewCell == new Vector2Int(px, py));
            yield return null; yield return new WaitForEndOfFrame();
            bool valid = ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable;
            Check("r1241 placement valid preview at " + px + "," + py, valid, "reason=" + ui.bm.PreviewDenyReason + " cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y);
            R1241BuildSnap("valid_start", frameRows);
            Vector2 qc; bool foundFill, okFill, redFill; int fillsN, vertsN;
            R1241BuildOverlay(out qc, out foundFill, out okFill, out redFill, out fillsN, out vertsN);
            Button confBtn = R1236Field(ui.placement, "confirmBtn") as Button;
            Image confImg = ui.placement.ConfirmVisualRect != null ? ui.placement.ConfirmVisualRect.GetComponent<Image>() : null;
            Image cancelImg = ui.placement.CancelVisualRect != null ? ui.placement.CancelVisualRect.GetComponent<Image>() : null;
            string confSprite = confImg != null && confImg.sprite != null ? confImg.sprite.name.ToLower() : "null";
            string cancelSprite = cancelImg != null && cancelImg.sprite != null ? cancelImg.sprite.name.ToLower() : "null";
            Check("r1241 placement valid green box check cross enabled", valid && foundFill && okFill && !redFill && ui.placement.ConfirmVisible && ui.placement.CancelVisible
                && confBtn != null && confBtn.interactable && confSprite.Contains("confirm") && cancelSprite.Contains("cancel"),
                "fill=" + foundFill + " ok=" + okFill + " red=" + redFill + " fills=" + fillsN + " confirm=" + confSprite + " cancel=" + cancelSprite + " btn=" + (confBtn != null && confBtn.interactable));
            RectTransform labelRt = R1236Field(ui.placement, "labelRt") as RectTransform;
            RectTransform reasonRt = R1236Field(ui.placement, "reasonRt") as RectTransform;
            bool labelVis = labelRt != null && labelRt.gameObject.activeInHierarchy;
            bool reasonVis = reasonRt != null && reasonRt.gameObject.activeInHierarchy;
            bool chipVis = R1241BuildChipActive(ui.placement, "chipHint");
            string chipTxt = R1241BuildChipText(ui.placement, "chipHint");
            Check("r1241 placement text overlays hidden", !labelVis && !reasonVis && !chipVis,
                "label=" + labelVis + " reason=" + reasonVis + " chip=" + chipVis + " chipText=" + chipTxt + " cachedLabel=" + ui.placement.LabelText + " cachedReason=" + ui.placement.ReasonText);
            Check("r1241 placement cached info kept without bubble", ui.placement.LabelText.Length > 0 && (!farFromRoad || ui.placement.ReasonText.Contains("未接")),
                "label=" + ui.placement.LabelText + " reason=" + ui.placement.ReasonText);
            yield return ShotWin("placement_valid.png");

            // 2) 真实拖动逐帧：中心吸附/虚影/选框/确认锚点零滞后
            yield return R1241BuildDragSample("drag", new Vector2(-150f, 70f), 8, frameRows);

            // 3) 边缘格与近景缩放
            int ex0, ey0;
            bool edgeFound = R123FindCell(stall, 0, true, out ex0, out ey0);
            Check("r1241 placement edge cell found", edgeFound, ex0 + "," + ey0);
            if (edgeFound)
            {
                yield return R123PanToCell(ex0, ey0, stall.width, stall.height, () => ui.bm.HasPreview && ui.bm.PreviewCell == new Vector2Int(ex0, ey0));
                yield return null; yield return new WaitForEndOfFrame();
                float targetZoom = cc.MinZoomSize;
                cc.ExternalZoom(targetZoom, null);
                float zt = Time.unscaledTime;
                while (Time.unscaledTime - zt < 1.5f && Mathf.Abs(cc.ExternalOrthoSize - targetZoom) > 0.03f) yield return null;
                yield return null; yield return new WaitForEndOfFrame();
                R1241BuildSnap("edge_near", frameRows);
                yield return R1241BuildDragSample("edge_drag", new Vector2(120f, -64f), 5, frameRows);
                Vector2 ccS = Vector2.zero, xxS = Vector2.zero;
                bool gotC = ui.placement.TryGetActionCenterSafe("confirm", out ccS) && ui.placement.TryGetActionCenterSafe("cancel", out xxS);
                bool inBounds = gotC && ccS.x >= 0f && ccS.x <= ui.Meta.W && ccS.y >= 0f && ccS.y <= ui.Meta.H && xxS.x >= 0f && xxS.x <= ui.Meta.W && xxS.y >= 0f && xxS.y <= ui.Meta.H;
                Check("r1241 placement edge near zoom buttons inside screen", inBounds && ui.placement.ConfirmVisible && ui.placement.CancelVisible,
                    "ortho=" + cc.ExternalOrthoSize.ToString("0.00", inv) + " confirm=" + ccS + " cancel=" + xxS + " screen=" + ui.Meta.W + "x" + ui.Meta.H);
                yield return ShotWin("placement_edge.png");
                cc.ExternalZoom(cc.MaxZoomSize, null);
                zt = Time.unscaledTime;
                while (Time.unscaledTime - zt < 1.5f && Mathf.Abs(cc.ExternalOrthoSize - cc.MaxZoomSize) > 0.03f) yield return null;
                yield return null; yield return new WaitForEndOfFrame();
                R1241BuildSnap("edge_far", frameRows);
                cc.ExternalZoom(orthoStart, null);
                zt = Time.unscaledTime;
                while (Time.unscaledTime - zt < 1.5f && Mathf.Abs(cc.ExternalOrthoSize - orthoStart) > 0.03f) yield return null;
                yield return null;
            }

            // 4) 压到已有建筑：红框、叉可点、勾禁用、确认无效
            ER3Building targetB = null;
            foreach (ER3Building b in e.buildings) { if (b != null && b.bid != "fountain" && b.state == 1) { targetB = b; break; } }
            if (targetB == null) foreach (ER3Building b in e.buildings) { if (b != null && b.bid != "fountain") { targetB = b; break; } }
            Check("r1241 placement invalid target building", targetB != null);
            if (targetB != null)
            {
                yield return R123PanToCell(targetB.x, targetB.y, ui.bm.PreviewFootprint.x, ui.bm.PreviewFootprint.y, () => ui.bm.HasPreview && !ui.bm.PreviewCanBuild, 5f);
                yield return null; yield return null; yield return new WaitForEndOfFrame();
                R1241BuildSnap("invalid_building", frameRows);
                Vector2 ic; bool iOk, iRed, iFound; int iFills, iVerts;
                R1241BuildOverlay(out ic, out iFound, out iOk, out iRed, out iFills, out iVerts);
                Check("r1241 placement invalid red box cancel cross", !ui.bm.PreviewCanBuild && iFound && iRed && !iOk && ui.placement.CancelVisible,
                    "cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " reason=" + ui.bm.PreviewDenyReason + " red=" + iRed + " ok=" + iOk + " fills=" + iFills);
                Button cb2 = R1236Field(ui.placement, "confirmBtn") as Button;
                Check("r1241 placement invalid confirm disabled", !ui.placement.ConfirmInteractable && cb2 != null && !cb2.interactable,
                    "confirm=" + ui.placement.ConfirmInteractable + " btn=" + (cb2 != null && cb2.interactable));
                int bc0 = e.buildings.Count; double bf0 = e.funds;
                bool clickedBad = R123ClickAction("confirm");
                yield return WaitReal(0.3f);
                Check("r1241 placement invalid confirm click does nothing", e.buildings.Count == bc0 && Math.Abs(e.funds - bf0) < 1e-6,
                    "clicked=" + clickedBad + " countΔ=" + (e.buildings.Count - bc0) + " fundsΔ=" + (e.funds - bf0).ToString("0.###", inv));
                yield return ShotWin("placement_invalid.png");
            }

            // 5) 跨日阻挡与跨日后重试
            yield return R123PanToCell(px, py, stall.width, stall.height, () => ui.bm.HasPreview && ui.bm.PreviewCell == new Vector2Int(px, py));
            yield return null; yield return new WaitForEndOfFrame();
            Check("r1241 placement back to valid preview", ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable, "cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " reason=" + ui.bm.PreviewDenyReason);
            R5TimeControl.DayEndHold = true;
            yield return null;
            int dc0 = e.buildings.Count; double df0 = e.funds;
            bool dClick = R123ClickAction("confirm");
            yield return WaitReal(0.2f);
            bool dPlaced = e.buildings.Count != dc0; double df1 = e.funds;
            string dToast = ui.LastToast ?? "";
            Check("r1241 placement dayendhold blocks confirm no charge",
                !dPlaced && Math.Abs(df1 - df0) < 1e-6 && dToast.Contains("日结中") && ui.placement.CurrentMode == R5PlacementUi.Mode.Place,
                "clicked=" + dClick + " placed=" + dPlaced + " fundsΔ=" + (df1 - df0).ToString("0.###", inv) + " toast=" + dToast + " mode=" + ui.placement.CurrentMode);
            yield return ShotWin("placement_crossday_blocked.png");
            R5TimeControl.DayEndHold = false;
            yield return null;
            crossRows.Add("dayendhold," + (dClick ? "1" : "0") + "," + (dPlaced ? "1" : "0") + "," + df0.ToString("0.##", inv) + "," + df1.ToString("0.##", inv) + "," + CsvField(dToast) + ",");

            int dayBefore = gm.day;
            int tc0 = e.buildings.Count; double tf0 = e.funds;
            gm.UpdateGameState(GameState.Transitioning);
            R1241Invoke(ui.placement, "OnConfirmClick");
            yield return null;
            bool extRefused = ui.bm != null && !ui.bm.ExternalConfirmPlacement(false);
            bool tPlaced = e.buildings.Count != tc0; double tf1 = e.funds;
            string tToast = ui.LastToast ?? "";
            Check("r1241 placement transitioning blocks confirm no charge",
                !tPlaced && Math.Abs(tf1 - tf0) < 1e-6 && tToast.Contains("日结中") && extRefused,
                "placed=" + tPlaced + " fundsΔ=" + (tf1 - tf0).ToString("0.###", inv) + " toast=" + tToast + " extRefused=" + extRefused);
            crossRows.Add("transitioning,1," + (tPlaced ? "1" : "0") + "," + tf0.ToString("0.##", inv) + "," + tf1.ToString("0.##", inv) + "," + CsvField(tToast) + ",");
            try
            {
                FieldInfo evf = typeof(GameManager).GetField("OnDayEnd", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                Action<int> ev = evf != null ? evf.GetValue(null) as Action<int> : null;
                if (ev != null) ev(dayBefore);
                MethodInfo mit = typeof(GameManager).GetMethod("DayTransitionCoroutine", BindingFlags.Instance | BindingFlags.NonPublic);
                IEnumerator co = mit != null ? mit.Invoke(gm, null) as IEnumerator : null;
                if (co != null) gm.StartCoroutine(co);
                else Debug.LogWarning("[R1241Placement] DayTransitionCoroutine missing");
            }
            catch (Exception ex) { Debug.LogWarning("[R1241Placement] day transition start failed: " + ex.Message); }
            float tw = Time.unscaledTime;
            bool reached = false;
            while (Time.unscaledTime - tw < 35f)
            {
                if (gm.day == dayBefore + 1 && gm.CurrentState == GameState.Normal) { reached = true; break; }
                yield return null;
            }
            yield return WaitReal(0.4f);
            ui = R5MobileUI.Instance;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.35f);
            ui = R5MobileUI.Instance;
            if (ui != null) ui.touch.InjectMode = true;
            float hw = Time.unscaledTime;
            while (ui != null && (!ui.Active || !ui.HudVisible) && Time.unscaledTime - hw < 5f) { yield return null; ui = R5MobileUI.Instance; }
            Check("r1241 placement day transition returns normal and exits placement", reached && gm.day == dayBefore + 1 && gm.CurrentState == GameState.Normal && e.day == dayBefore + 1 && ui != null && ui.placement.CurrentMode == R5PlacementUi.Mode.None,
                "reached=" + reached + " day=" + gm.day + " engDay=" + e.day + " state=" + gm.CurrentState + " mode=" + (ui != null ? ui.placement.CurrentMode.ToString() : "null"));
            crossRows.Add("after_transition,0,0,0,0," + CsvField("day=" + gm.day + " state=" + gm.CurrentState) + ",");
            if (reached) { try { if (UnlockManager.Instance != null) UnlockManager.Instance.CheckForUnlocks(gm.day); } catch { } }

            bool retryClicked = false, retryPlaced = false, retryCharged = false;
            double rf0 = 0, rf1 = 0; int rc0 = 0;
            int rpx = -1, rpy = -1;
            bool rcell = R123FindCell(stall, 0, false, out rpx, out rpy);
            if (reached && rcell && gm.CurrentState == GameState.Normal && ui != null && !ui.dayIntro.Visible)
            {
                yield return R123StartCard("stall");
                yield return R123PanToCell(rpx, rpy, stall.width, stall.height, () => ui.bm.HasPreview && ui.bm.PreviewCell == new Vector2Int(rpx, rpy));
                yield return null; yield return new WaitForEndOfFrame();
                bool rvalid = ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable;
                rc0 = e.buildings.Count; rf0 = e.funds;
                retryClicked = R123ClickAction("confirm");
                yield return WaitReal(0.35f);
                retryPlaced = e.buildings.Count == rc0 + 1 && rvalid;
                rf1 = e.funds;
                retryCharged = Math.Abs((rf0 - rf1) - R5Data.UnitCost(stall)) < 0.08;
                Check("r1241 placement retry after day succeeds charges once", retryPlaced && retryCharged && ui.placement.CurrentMode == R5PlacementUi.Mode.None,
                    "valid=" + rvalid + " clicked=" + retryClicked + " countΔ=" + (e.buildings.Count - rc0) + " fundsΔ=" + (rf1 - rf0).ToString("0.##", inv) + " cost=" + R5Data.UnitCost(stall).ToString("0.##", inv));
                yield return ShotWin("placement_crossday_retry.png");
                yield return R123CleanupPlacement();
            }
            else Check("r1241 placement retry after day succeeds charges once", false, "reached=" + reached + " cell=" + rcell + " state=" + gm.CurrentState);
            crossRows.Add("retry," + (retryClicked ? "1" : "0") + "," + (retryPlaced ? "1" : "0") + "," + rf0.ToString("0.##", inv) + "," + rf1.ToString("0.##", inv) + "," + CsvField(ui != null ? ui.LastToast ?? "" : "") + "," + ((retryPlaced && retryCharged) ? "1" : "0"));

            // 6) 道路两段：锁起点、直线拖终点、确认铺路；断路红格
            yield return R123CleanupPlacement();
            BuildingData road = R5Data.DataFor("road", false);
            Check("r1241 placement road data", road != null);
            if (road != null)
            {
                yield return R123StartCard("road");
                Vector2Int startC, endC, badEnd; List<Vector2Int> path;
                bool plan = R123FindRoadPlan(road, out startC, out endC, out path, out badEnd);
                Check("r1241 placement road plan", plan && path.Count >= 2, "start=" + startC.x + "," + startC.y + " end=" + endC.x + "," + endC.y + " n=" + path.Count + " bad=" + badEnd.x + "," + badEnd.y);
                if (plan)
                {
                    yield return R123PanToCell(startC.x, startC.y, road.width, road.height,
                        () => ui.placement.RoadStartCell == startC && ui.placement.RoadPhase == R123RoadPhase.Start);
                    yield return null; yield return new WaitForEndOfFrame();
                    Check("r1241 placement road start ready", ui.placement.CurrentMode == R5PlacementUi.Mode.Road && ui.placement.RoadPhase == R123RoadPhase.Start && ui.placement.ConfirmInteractable && ui.placement.RoadPathCount == 1,
                        "phase=" + ui.placement.RoadPhase + " confirm=" + ui.placement.ConfirmInteractable + " path=" + ui.placement.RoadPathCount + " hint=" + ui.placement.RoadHintText);
                    yield return ShotWin("placement_road_start.png");
                    bool lockClick = R123ClickAction("confirm");
                    yield return null; yield return null;
                    Check("r1241 placement road start locked", lockClick && ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadHasStart && ui.placement.RoadLockedStartCell == startC && !ui.placement.MapDragPansCamera,
                        "phase=" + ui.placement.RoadPhase + " locked=" + ui.placement.RoadHasStart + " cell=" + ui.placement.RoadLockedStartCell.x + "," + ui.placement.RoadLockedStartCell.y + " mapPan=" + ui.placement.MapDragPansCamera);
                    Vector2 sp = R123RoadStartPx(startC, road.width, road.height);
                    Vector2 ep = R123FootprintCenterPx(endC.x, endC.y, road.width, road.height);
                    Vector2 camBefore = cc.ExternalPosition;
                    yield return R123InjectRoadDrag(sp, ep - sp, 78);
                    yield return WaitReal(0.25f);
                    float camMoved = Vector2.Distance(cc.ExternalPosition, camBefore);
                    int steps = path.Count;
                    bool pathOk = ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadPathCount == steps && ui.placement.RoadAllCellsValid && ui.placement.ConfirmInteractable;
                    Check("r1241 placement road drag from locked start no pan", camMoved < 0.02f && pathOk,
                        "camMoved=" + camMoved.ToString("0.000", inv) + " path=" + ui.placement.RoadPathCount + " want=" + steps + " valid=" + ui.placement.RoadAllCellsValid + " confirm=" + ui.placement.ConfirmInteractable + " reason=" + ui.placement.RoadReasonText);
                    yield return ShotWin("placement_road_locked.png");
                    int roadsBefore = CountRoads(); double rfRoad0 = e.funds;
                    bool roadConfirm = R123ClickAction("confirm");
                    yield return WaitReal(0.45f);
                    int roadDelta = CountRoads() - roadsBefore;
                    Check("r1241 placement road confirm places straight path", roadConfirm && roadDelta == steps && ui.placement.CurrentMode == R5PlacementUi.Mode.None,
                        "clicked=" + roadConfirm + " placed=" + roadDelta + " want=" + steps + " mode=" + ui.placement.CurrentMode + " fundsΔ=" + (e.funds - rfRoad0).ToString("0.##", inv));
                    yield return R123CleanupPlacement();
                }
                yield return R123CleanupPlacement();
                yield return R123StartCard("road");
                Vector2Int s2, e2, bad2; List<Vector2Int> path2;
                bool plan2 = R123FindRoadPlan(road, out s2, out e2, out path2, out bad2);
                bool badOk = plan2 && bad2.x >= 0 && bad2.y >= 0;
                Check("r1241 placement road break plan", badOk, "start=" + s2.x + "," + s2.y + " end=" + e2.x + "," + e2.y + " bad=" + bad2.x + "," + bad2.y);
                if (badOk)
                {
                    yield return R123PanToCell(s2.x, s2.y, road.width, road.height,
                        () => ui.placement.RoadStartCell == s2 && ui.placement.RoadPhase == R123RoadPhase.Start);
                    yield return null; yield return new WaitForEndOfFrame();
                    bool lock2 = R123ClickAction("confirm");
                    yield return null; yield return null;
                    Vector2 sp2 = R123RoadStartPx(s2, road.width, road.height);
                    Vector2 bp2 = R123FootprintCenterPx(bad2.x, bad2.y, road.width, road.height);
                    yield return R123InjectRoadDrag(sp2, bp2 - sp2, 79);
                    yield return WaitReal(0.25f);
                    bool breakValid = !ui.placement.RoadAllCellsValid && !ui.placement.ConfirmInteractable && ui.placement.RoadPathCount >= path2.Count;
                    Vector2 bc; bool bOk, bRed, bFound; int bFills, bVerts;
                    R1241BuildOverlay(out bc, out bFound, out bOk, out bRed, out bFills, out bVerts);
                    RectTransform brl = R1236Field(ui.placement, "labelRt") as RectTransform;
                    RectTransform brr = R1236Field(ui.placement, "reasonRt") as RectTransform;
                    bool noBubble = !(brl != null && brl.gameObject.activeInHierarchy) && !(brr != null && brr.gameObject.activeInHierarchy);
                    Check("r1241 placement road break invalid cells block confirm no bubble", lock2 && breakValid && bFound && bRed && noBubble && ui.placement.RoadReasonText.Length > 0,
                        "phase=" + ui.placement.RoadPhase + " path=" + ui.placement.RoadPathCount + " valid=" + ui.placement.RoadAllCellsValid + " confirm=" + ui.placement.ConfirmInteractable + " red=" + bRed + " ok=" + bOk + " fills=" + bFills + " noBubble=" + noBubble + " reason=" + ui.placement.RoadReasonText);
                    yield return ShotWin("placement_road_break.png");
                    R123ClickAction("cancel");
                    yield return WaitReal(0.25f);
                    yield return R123CleanupPlacement();
                }
            }

            // 7) 旋转：优先非方形占地
            yield return R123CleanupPlacement();
            yield return PrepareDay(5);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            if (ui != null) ui.touch.InjectMode = true;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.25f);
            string rotBid = "";
            BuildingData rotData = null;
            int rx0 = -1, ry0 = -1;
            var rotList = new List<string>();
            try
            {
                List<object> bl = EconomyR3Api.BuildableList();
                for (int bi = 0; bi < bl.Count; bi++)
                {
                    Dictionary<string, object> bd = bl[bi] as Dictionary<string, object>;
                    if (bd == null) continue;
                    if (J.Int(bd, "w") != J.Int(bd, "h"))
                    {
                        string bid0 = J.Str(bd, "id");
                        if (!string.IsNullOrEmpty(bid0) && !rotList.Contains(bid0)) rotList.Add(bid0);
                    }
                }
            }
            catch { }
            rotList.AddRange(new[] { "row_house", "stone_house", "fish_shop", "grocery", "courtyard_house", "garden_cabin", "harbor_hut" });
            string[] rotCands = rotList.ToArray();
            for (int ci = 0; ci < rotCands.Length; ci++)
            {
                string cand = rotCands[ci];
                BuildingData dd = R5Data.DataFor(cand, false);
                if (dd == null) continue;
                int catI, cardI;
                if (!F9FindCard(cand, R5Data.IsNgPlus(), out catI, out cardI)) continue;
                if (dd.width == dd.height && rotData != null) continue;
                int tx, ty;
                if (!R123FindCell(dd, 0, false, out tx, out ty)) continue;
                rotBid = cand; rotData = dd; rx0 = tx; ry0 = ty;
                if (dd.width != dd.height) break;
            }
            Check("r1241 placement rotation building available", rotData != null, "bid=" + rotBid);
            if (rotData != null)
            {
                yield return R123StartCard(rotBid);
                bool rotMode = ui.placement.CurrentMode == R5PlacementUi.Mode.Place && ui.bm.HasPreview && ui.bm.SelectedBuilding != null && ui.bm.SelectedBuilding.name == rotData.name;
                Vector2Int fp0 = ui.bm.PreviewFootprint;
                yield return R123PanToCell(rx0, ry0, fp0.x, fp0.y, () => ui.bm.HasPreview && ui.bm.PreviewCell == new Vector2Int(rx0, ry0));
                yield return null; yield return new WaitForEndOfFrame();
                bool rotVisible = ui.placement.RotateVisible;
                yield return R123RotateTo(1);
                yield return null;
                int orient = ui.bm.PreviewOrientation & 1;
                if (orient != 1 && ui.bm.CanRotateSelected) { ui.bm.ExternalRotatePreview(); orient = ui.bm.PreviewOrientation & 1; }
                Vector2Int fp1 = ui.bm.PreviewFootprint;
                Vector2Int wantFp = rotData.width != rotData.height ? new Vector2Int(rotData.height, rotData.width) : fp0;
                int rtx = -1, rty = -1;
                bool cell2 = R123FindCell(rotData, 1, false, out rtx, out rty);
                if (cell2)
                    yield return R123PanToCell(rtx, rty, fp1.x, fp1.y, () => ui.bm.HasPreview && ui.bm.PreviewCell == new Vector2Int(rtx, rty));
                yield return null; yield return new WaitForEndOfFrame();
                R1241BuildSnap("rot1_start", frameRows);
                yield return R1241BuildDragSample("rot1_drag", new Vector2(-132f, 62f), 6, frameRows);
                Check("r1241 placement rotation toggles footprint and syncs", rotMode && orient == 1 && fp1 == wantFp && rotVisible,
                    "bid=" + rotBid + " rotMode=" + rotMode + " rotateVisible=" + rotVisible + " orient=" + orient + " fp0=" + fp0.x + "x" + fp0.y + " fp1=" + fp1.x + "x" + fp1.y + " want=" + wantFp.x + "x" + wantFp.y);
                yield return ShotWin("placement_rotated.png");
                yield return R123CleanupPlacement();
            }

            ui = R5MobileUI.Instance;
            if (ui != null && ui.placement != null)
            {
                Check("r1241 placement per-frame center snap and ghost sync", r1241BuildSamples >= 20 && r1241BuildLagFrames == 0 && r1241BuildMaxGhost < 1.5f,
                    "samples=" + r1241BuildSamples + " lag=" + r1241BuildLagFrames + " maxGhostPx=" + r1241BuildMaxGhost.ToString("0.000", inv) + " diag=" + r1241BuildDiag);
                Check("r1241 placement per-frame box and confirm anchor sync", r1241BuildBoxErr == 0 && r1241BuildConfirmErr == 0 && r1241BuildNoFill == 0,
                    "boxErr=" + r1241BuildBoxErr + " confirmErr=" + r1241BuildConfirmErr + " noFill=" + r1241BuildNoFill + " maxBoxPx=" + r1241BuildMaxBox.ToString("0.000", inv) + " maxConfirmPx=" + r1241BuildMaxConfirm.ToString("0.000", inv) + " diag=" + r1241BuildDiag);
                Check("r1241 placement no label hint reason leak in place mode", r1241BuildTextLeak == 0, "leaks=" + r1241BuildTextLeak + " " + r1241BuildDiag);
            }
            try
            {
                File.WriteAllText(Path.Combine(outDir, "placement_frames.csv"), string.Join("\n", frameRows.ToArray()) + "\n", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(outDir, "placement_crossday.csv"), string.Join("\n", crossRows.ToArray()) + "\n", new UTF8Encoding(false));
            }
            catch (Exception ex) { Check("r1241 placement csv written", false, ex.Message); }
            Debug.Log("[R1241Placement] done samples=" + r1241BuildSamples + " lag=" + r1241BuildLagFrames + " boxErr=" + r1241BuildBoxErr + " confErr=" + r1241BuildConfirmErr + " textLeak=" + r1241BuildTextLeak);
        }

        // ======================= #7 施工尘雾 =======================

        private string R1241BuildVisible(BuildingInstance inst)
        {
            if (inst == null) return "none";
            Transform child = inst.transform.Find("[R123Construction]");
            if (child != null && child.gameObject.activeInHierarchy)
            {
                SpriteRenderer csr = child.GetComponent<SpriteRenderer>();
                if (csr != null && csr.enabled && csr.sprite != null) return "stage:" + csr.sprite.name;
            }
            SpriteRenderer main = inst.GetComponent<SpriteRenderer>();
            if (main != null && main.enabled && main.sprite != null) return "main:" + main.sprite.name;
            return "none";
        }

        private string R1241BuildStageName(BuildingInstance inst, ER3Building b, int stage)
        {
            Sprite s = R123ConstructionVisual.StageSprite(inst, b, stage);
            return s != null ? s.name : "null";
        }

        private string R1241BuildMainName(BuildingInstance inst)
        {
            SpriteRenderer main = inst != null ? inst.GetComponent<SpriteRenderer>() : null;
            return main != null && main.sprite != null ? main.sprite.name : "null";
        }

        private bool R1241BuildStageChild(BuildingInstance inst)
        {
            if (inst == null) return false;
            Transform child = inst.transform.Find("[R123Construction]");
            return child != null && child.gameObject.activeInHierarchy;
        }

        private static bool R1241BuildContains(Bounds outer, Bounds inner, float tol)
        {
            return outer.min.x <= inner.min.x + tol && outer.max.x >= inner.max.x - tol && outer.min.y <= inner.min.y + tol && outer.max.y >= inner.max.y - tol;
        }

        private static double R1241BuildXpTotal(ER3Engine e)
        {
            return e != null ? e.xp + e.PendingAmount("xp") : 0.0;
        }

        private string R1241BuildFrameRow(BuildingInstance inst, ER3Building b, double xpTotal, string zeroTag)
        {
            var inv = CultureInfo.InvariantCulture;
            float elapsed, remaining, coverAlpha; bool swapDone; int layers; string phase; Bounds cb, vb;
            bool active = R1236ConstructionSmoke.TryDebug(inst, out elapsed, out remaining, out coverAlpha, out swapDone, out layers, out phase, out cb, out vb);
            if (!active) { phase = zeroTag ?? "none"; elapsed = 0f; remaining = 0f; coverAlpha = 0f; }
            bool contains = !active || R1241BuildContains(cb, vb, 0.02f);
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            double simT = rt != null && rt.engine != null ? rt.engine.t : 0.0;
            int plays = R1236ConstructionSmoke.PlayCount(inst);
            return Time.frameCount + "," + simT.ToString("0.000", inv) + "," + Time.unscaledTime.ToString("0.000", inv) + "," + phase + ","
                + elapsed.ToString("0.000", inv) + "," + remaining.ToString("0.000", inv) + "," + coverAlpha.ToString("0.000", inv) + "," + layers + ","
                + (swapDone ? "1" : "0") + "," + R1241BuildMainName(inst) + "," + R1241BuildVisible(inst) + "," + (contains ? "1" : "0") + ","
                + plays + "," + xpTotal.ToString("0.000", inv);
        }

        private IEnumerator R1241BuildQuickTap(Vector2 p, int id)
        {
            ui.touch.InjectMode = true;
            ui.touch.InjectDown(id, p);
            yield return null;
            ui.touch.InjectUp(id, p);
            yield return null;
        }

        private IEnumerator R1241BuildPlace(string bid)
        {
            r1241BuildPlacedUid = -1; r1241BuildPlaceDiag = "";
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            BuildingData d = R5Data.DataFor(bid, false);
            if (e == null || d == null || ui == null) { r1241BuildPlaceDiag = "missing runtime/data"; yield break; }
            var before = new HashSet<int>();
            for (int i = 0; i < e.buildings.Count; i++) before.Add(e.buildings[i].uid);
            yield return R123StartCard(bid);
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.Place) { r1241BuildPlaceDiag = "not in place mode mode=" + ui.placement.CurrentMode; yield return R123CleanupPlacement(); yield break; }
            int px = -1, py = -1;
            if (!R123FindCell(d, 0, false, out px, out py)) { r1241BuildPlaceDiag = "no cell"; yield return R123CleanupPlacement(); yield break; }
            yield return R123PanToCell(px, py, d.width, d.height, () => ui.bm.HasPreview && ui.bm.PreviewCell == new Vector2Int(px, py));
            yield return null;
            if (!(ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable))
            {
                r1241BuildPlaceDiag = "preview invalid cell=" + px + "," + py + " reason=" + ui.bm.PreviewDenyReason + " funds=" + e.funds.ToString("0.##", CultureInfo.InvariantCulture);
                yield return R123CleanupPlacement();
                yield break;
            }
            bool clicked = R123ClickAction("confirm");
            for (int i = 0; i < e.buildings.Count; i++)
                if (!before.Contains(e.buildings[i].uid)) { r1241BuildPlacedUid = e.buildings[i].uid; break; }
            r1241BuildPlaceDiag = "clicked=" + clicked + " uid=" + r1241BuildPlacedUid + " cell=" + px + "," + py + " toast=" + (ui != null ? ui.LastToast : "");
        }

        private IEnumerator RunR1241Construction()
        {
            Application.runInBackground = true;
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui = R5MobileUI.Instance;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.35f);
            Check("r1241 construction ready", ui != null && gm != null && e != null && e.manual && !PrologueBridge.TutorialActive && gm.CurrentState == GameState.Normal,
                "state=" + (gm != null ? gm.CurrentState.ToString() : "null") + " manual=" + (e != null && e.manual) + " tutorial=" + PrologueBridge.TutorialActive);
            if (ui == null || gm == null || e == null) yield break;
            ui.touch.InjectMode = true;
            R1241BuildSpeed(1);
            yield return null;
            Check("r1241 construction speed 1x", R5TimeControl.SpeedIndex == 1 && Mathf.Abs(R5TimeControl.Scale - 1f) < 1e-4f, "idx=" + R5TimeControl.SpeedIndex + " scale=" + R5TimeControl.Scale);
            var inv = CultureInfo.InvariantCulture;
            string frameHead = "frame,t_sim,t_real,phase,elapsed,remaining,cover_alpha,dust_layers,swap_done,main_sprite,stage_sprite,bounds_contains_visible,play_count,xp";
            var frameRows = new List<string> { frameHead };
            var singleRows = new List<string> { frameHead };
            var timingRows = new List<string> { "case,building,plays,swap_sim,end_sim,swap_wall,end_wall,cover_at_swap,contains_ok,dust_layers,xp_before,xp_after,toast_log" };

            // ---- 1 号楼：落地首帧工地 + 连点每段推进一次 + 三秒完整相位
            double xpStart = R1241BuildXpTotal(e);
            yield return R1241BuildPlace("harbor_hut");
            int uid1 = r1241BuildPlacedUid;
            ER3Building b1 = null; BuildingInstance inst1 = null;
            if (uid1 > 0 && e.by_uid.TryGetValue(uid1, out b1)) inst1 = r3.InstanceForUid(uid1);
            Check("r1241 construction 1 placed", uid1 > 0 && b1 != null && inst1 != null, r1241BuildPlaceDiag);
            if (inst1 == null) yield break;
            string main1 = R1241BuildMainName(inst1);
            string st0_1 = R1241BuildStageName(inst1, b1, 0);
            string visFirst = R1241BuildVisible(inst1);
            bool childFirst = R1241BuildStageChild(inst1);
            SpriteRenderer mainSr1 = inst1.GetComponent<SpriteRenderer>();
            bool mainEnFirst = mainSr1 != null && mainSr1.enabled;
            Check("r1241 construction 1 first frame is site no final flash",
                childFirst && !mainEnFirst && visFirst == "stage:" + st0_1 && b1.state == 0 && b1.build_stage == 0 && !R1236HasChild(inst1, "Scaffold"),
                "vis=" + visFirst + " want=stage:" + st0_1 + " child=" + childFirst + " mainEnabled=" + mainEnFirst + " main=" + main1 + " state=" + b1.state + " stage=" + b1.build_stage + "/" + b1.build_stages + " scaffold=" + R1236HasChild(inst1, "Scaffold"));
            frameRows.Add(R1241BuildFrameRow(inst1, b1, R1241BuildXpTotal(e), "site_pre"));
            yield return null;
            string visNext = R1241BuildVisible(inst1);
            Check("r1241 construction 1 next frame still site", visNext == "stage:" + st0_1 && mainSr1 != null && !mainSr1.enabled, "vis=" + visNext);
            frameRows.Add(R1241BuildFrameRow(inst1, b1, R1241BuildXpTotal(e), "site_pre"));
            yield return WaitReal(0.2f);
            Vector2 body1;
            bool bodyOk1 = R123BodyPointFor(inst1, b1, out body1);
            Check("r1241 construction 1 body point", bodyOk1, body1.ToString());

            int toast0 = ui.ToastLog.Count;
            double xpBefore = R1241BuildXpTotal(e);
            int playsBefore = R1236ConstructionSmoke.TotalPlays;
            int pc0 = R1236ConstructionSmoke.PlayCount(inst1);
            float tTap1 = Time.unscaledTime;
            yield return R1241BuildQuickTap(body1, 95);
            int stageA1 = b1.build_stage; int pcA1 = R1236ConstructionSmoke.PlayCount(inst1);
            double xpA1 = R1241BuildXpTotal(e);
            Check("r1241 construction 1 tap advances one stage starts smoke", stageA1 == 1 && b1.state == 0 && pcA1 == pc0 + 1 && R1236ConstructionSmoke.DebugActive(inst1) && R1236ConstructionSmoke.TotalPlays == playsBefore + 1,
                "stage=" + stageA1 + " state=" + b1.state + " play=" + pcA1 + " active=" + R1236ConstructionSmoke.DebugActive(inst1));
            Check("r1241 construction 1 tap no xp yet", Math.Abs(xpA1 - xpBefore) < 1e-6, "xpΔ=" + (xpA1 - xpBefore).ToString("0.###", inv));

            float tTap2 = -1f, tSwapMain = -1f, tEndMain = -1f;
            float swapElapsed = -1f, coverAtSwap = -1f, lastElapsed = 0f, lastCover = 0f;
            bool containsAtSwap = false, sawHold = false, sawDiss = false, containsAllHold = true, sawEnd = false, sawFinalBeforeSwap = false, didTaps = false;
            int layersAtSwap = 0; string preSwapVis = visNext, swapVis = "";
            double xpAtDouble = xpA1, xpEnd1 = xpBefore;
            bool tapsOk = false, completeOk = false; string tapDiag = "";
            int guard = 0;
            while (guard++ < 1200)
            {
                yield return null;
                if (!didTaps && R1236ConstructionSmoke.DebugActive(inst1))
                {
                    float el; float rf; float ca; bool sw; int dl; string ph; Bounds cbx, vbx;
                    if (R1236ConstructionSmoke.TryDebug(inst1, out el, out rf, out ca, out sw, out dl, out ph, out cbx, out vbx) && el >= 0.26f)
                    {
                        didTaps = true;
                        float dtTap2 = Time.unscaledTime - tTap1;
                        int s0 = b1.build_stage; int pcP = R1236ConstructionSmoke.PlayCount(inst1);
                        yield return R1241BuildQuickTap(body1, 96);
                        int s1 = b1.build_stage; int pcQ = R1236ConstructionSmoke.PlayCount(inst1);
                        tTap2 = Time.unscaledTime;
                        yield return R1241BuildQuickTap(body1, 97);
                        int s2 = b1.build_stage; int pcR = R1236ConstructionSmoke.PlayCount(inst1);
                        xpAtDouble = R1241BuildXpTotal(e);
                        int stages = b1.build_stages;
                        bool tap2Adv = s1 == s0 + 1 && pcQ == pcP + 1;
                        bool tap3Adv = s1 < stages ? (s2 == s1 + 1 && pcR == pcQ + 1) : (s2 == s1 && pcR == pcQ);
                        tapsOk = tap2Adv && tap3Adv && dtTap2 < 0.35f && el < 0.6f;
                        completeOk = b1.state == 1 && b1.build_stage == stages;
                        tapDiag = "stages=" + stages + " s=" + s0 + "→" + s1 + "→" + s2 + " pc=" + pcP + "→" + pcQ + "→" + pcR + " dtTap2=" + dtTap2.ToString("0.000", inv) + " el=" + el.ToString("0.000", inv);
                    }
                }
                float elapsed2 = 0f, remaining2 = 0f, cover2 = 0f; bool swap2 = false; int layers2 = 0; string phase2 = ""; Bounds cb2 = new Bounds(), vb2 = new Bounds();
                bool act2 = R1236ConstructionSmoke.DebugActive(inst1) && R1236ConstructionSmoke.TryDebug(inst1, out elapsed2, out remaining2, out cover2, out swap2, out layers2, out phase2, out cb2, out vb2);
                if (act2)
                {
                    lastElapsed = elapsed2; lastCover = cover2;
                    bool contains2 = R1241BuildContains(cb2, vb2, 0.02f);
                    string visNow = R1241BuildVisible(inst1);
                    if (!swap2)
                    {
                        preSwapVis = visNow;
                        if (visNow.StartsWith("main:")) sawFinalBeforeSwap = true;
                    }
                    if (swap2 && swapElapsed < 0f)
                    {
                        swapElapsed = elapsed2; coverAtSwap = cover2; containsAtSwap = contains2; layersAtSwap = layers2;
                        swapVis = visNow; tSwapMain = Time.unscaledTime;
                        Check("r1241 construction 1 swap covered at 0.6s switches sprite",
                            Mathf.Abs(elapsed2 - R1236ConstructionSmoke.SwapTime) <= 0.06f && cover2 >= 0.99f && contains2 && visNow != preSwapVis && visNow == (b1.state == 1 ? "main:" + R1241BuildMainName(inst1) : "stage:" + R1241BuildStageName(inst1, b1, b1.build_stage)),
                            "elapsed=" + elapsed2.ToString("0.000", inv) + " cover=" + cover2.ToString("0.00", inv) + " contains=" + contains2 + " pre=" + preSwapVis + " swap=" + visNow + " layers=" + layers2 + " coverBounds=" + cb2 + " visible=" + vb2);
                    }
                    if (phase2 == "hold") { sawHold = true; if (!contains2) containsAllHold = false; }
                    if (phase2 == "dissipate") sawDiss = true;
                    frameRows.Add(R1241BuildFrameRow(inst1, b1, R1241BuildXpTotal(e), null));
                }
                else if (didTaps)
                {
                    sawEnd = true; tEndMain = Time.unscaledTime;
                    break;
                }
                else
                {
                    frameRows.Add(R1241BuildFrameRow(inst1, b1, R1241BuildXpTotal(e), null));
                }
            }
            xpEnd1 = R1241BuildXpTotal(e);
            var toastsAdded = new List<string>();
            for (int i = toast0; i < ui.ToastLog.Count; i++) toastsAdded.Add(ui.ToastLog[i] ?? "");
            string toastJoined = string.Join(";", toastsAdded.ToArray());
            bool stageToast = false;
            for (int i = 0; i < toastsAdded.Count; i++) if (toastsAdded[i].Contains("施工") || toastsAdded[i].Contains("完成")) stageToast = true;
            Check("r1241 construction 1 repeated taps inside debounce each advance once", tapsOk && completeOk, tapDiag + " state=" + b1.state);
            Check("r1241 construction 1 advance emits no stage or finish toast", !stageToast && !(ui.LastToast ?? "").Contains("施工"), "toasts=[" + toastJoined + "] last=" + ui.LastToast);
            Check("r1241 construction 1 phases rise swap hold dissipate end", didTaps && swapElapsed > 0.58f && swapElapsed < 0.72f && sawHold && sawDiss && sawEnd && lastElapsed >= 2.95f && lastElapsed <= 3.12f && lastCover < 0.2f,
                "swap=" + swapElapsed.ToString("0.000", inv) + " end=" + lastElapsed.ToString("0.000", inv) + " coverSwap=" + coverAtSwap.ToString("0.00", inv) + " lastCover=" + lastCover.ToString("0.00", inv) + " hold=" + sawHold + " diss=" + sawDiss + " end=" + sawEnd);
            Check("r1241 construction 1 cover contains whole visible building at swap and hold", containsAtSwap && containsAllHold && layersAtSwap >= 1,
                "containsSwap=" + containsAtSwap + " holdAll=" + containsAllHold + " layers=" + layersAtSwap);
            Check("r1241 construction 1 no finished sprite flash before swap", !sawFinalBeforeSwap && preSwapVis == "stage:" + st0_1 && swapVis == (b1.state == 1 ? "main:" + R1241BuildMainName(inst1) : "stage:" + R1241BuildStageName(inst1, b1, b1.build_stage)),
                "preSwap=" + preSwapVis + " swap=" + swapVis + " final=" + main1 + " flash=" + sawFinalBeforeSwap);
            Check("r1241 construction 1 final visible main no scaffold", b1.state == 1 && R1241BuildVisible(inst1) == "main:" + R1241BuildMainName(inst1) && mainSr1 != null && mainSr1.enabled && !R1241BuildStageChild(inst1) && !R1236HasChild(inst1, "Scaffold"),
                "state=" + b1.state + " vis=" + R1241BuildVisible(inst1) + " mainEnabled=" + (mainSr1 != null && mainSr1.enabled) + " child=" + R1241BuildStageChild(inst1) + " scaffold=" + R1236HasChild(inst1, "Scaffold"));
            Check("r1241 construction 1 xp awarded once only on completion", Math.Abs(xpA1 - xpBefore) < 1e-6 && Math.Abs((xpAtDouble - xpBefore) - (b1.state == 1 ? e.Prog.xp_build_complete : 0.0)) < 1e-6 && Math.Abs(xpEnd1 - xpAtDouble) < 1e-6,
                "xpBefore=" + xpBefore.ToString("0.###", inv) + " afterTap1=" + xpA1.ToString("0.###", inv) + " afterTaps=" + xpAtDouble.ToString("0.###", inv) + " end=" + xpEnd1.ToString("0.###", inv) + " perComplete=" + e.Prog.xp_build_complete.ToString("0.###", inv));
            timingRows.Add("repeat_taps,harbor_hut," + R1236ConstructionSmoke.PlayCount(inst1) + "," + swapElapsed.ToString("0.000", inv) + "," + lastElapsed.ToString("0.000", inv) + ","
                + (tSwapMain > 0f && tTap2 > 0f ? (tSwapMain - tTap2).ToString("0.000", inv) : "") + "," + (tEndMain > 0f && tTap2 > 0f ? (tEndMain - tTap2).ToString("0.000", inv) : "") + ","
                + coverAtSwap.ToString("0.000", inv) + "," + ((containsAtSwap && containsAllHold) ? "1" : "0") + "," + layersAtSwap + ","
                + xpBefore.ToString("0.00", inv) + "," + xpEnd1.ToString("0.00", inv) + "," + CsvField(toastJoined));
            yield return null;
            bool lingering1 = GameObject.Find("[R1236Smoke]") != null;
            Check("r1241 construction 1 dust cleared after end", !lingering1 && !R1236ConstructionSmoke.DebugActive(inst1), "smokeRoot=" + lingering1);
            // 完成后多点一下不重复发经验/播放
            double xpT1 = R1241BuildXpTotal(e); int pcT1 = R1236ConstructionSmoke.PlayCount(inst1);
            yield return R1241BuildQuickTap(body1, 98);
            Check("r1241 construction 1 tap after completion inert", Math.Abs(R1241BuildXpTotal(e) - xpT1) < 1e-6 && R1236ConstructionSmoke.PlayCount(inst1) == pcT1 && !R1236ConstructionSmoke.DebugActive(inst1),
                "xpΔ=" + (R1241BuildXpTotal(e) - xpT1).ToString("0.###", inv) + " plays=" + R1236ConstructionSmoke.PlayCount(inst1));

            // ---- 2 号楼：单步 1x 全相位截图 + 第二步暂停冻结恢复
            yield return R1241BuildPlace("harbor_hut");
            int uid2 = r1241BuildPlacedUid;
            ER3Building b2 = null; BuildingInstance inst2 = null;
            if (uid2 > 0 && e.by_uid.TryGetValue(uid2, out b2)) inst2 = r3.InstanceForUid(uid2);
            Check("r1241 construction 2 placed", uid2 > 0 && uid2 != uid1 && b2 != null && inst2 != null, r1241BuildPlaceDiag);
            if (inst2 == null) yield break;
            string main2 = R1241BuildMainName(inst2);
            string st0_2 = R1241BuildStageName(inst2, b2, 0);
            string st1_2 = R1241BuildStageName(inst2, b2, 1);
            string vis2First = R1241BuildVisible(inst2);
            SpriteRenderer mainSr2 = inst2.GetComponent<SpriteRenderer>();
            Check("r1241 construction 2 first frame is site no final flash",
                R1241BuildStageChild(inst2) && mainSr2 != null && !mainSr2.enabled && vis2First == "stage:" + st0_2 && b2.state == 0 && b2.build_stage == 0 && !R1236HasChild(inst2, "Scaffold"),
                "vis=" + vis2First + " want=stage:" + st0_2 + " mainEnabled=" + (mainSr2 != null && mainSr2.enabled) + " state=" + b2.state + " stage=" + b2.build_stage + "/" + b2.build_stages);
            yield return null; yield return WaitReal(0.2f);
            Vector2 body2;
            bool bodyOk2 = R123BodyPointFor(inst2, b2, out body2);
            Check("r1241 construction 2 body point", bodyOk2, body2.ToString());
            double xpB2Before = R1241BuildXpTotal(e);
            float tTap2a = Time.unscaledTime;
            yield return R1241BuildQuickTap(body2, 101);
            Check("r1241 construction 2 tap1 stage", b2.build_stage == 1 && b2.state == 0 && R1236ConstructionSmoke.PlayCount(inst2) == 1,
                "stage=" + b2.build_stage + " state=" + b2.state + " pc=" + R1236ConstructionSmoke.PlayCount(inst2));
            float s1Swap = -1f, s1Cover = -1f, s1Last = 0f, s1LastCover = 0f, s1TSwap = -1f, s1TEnd = -1f;
            bool s1Contains = false, s1HoldAll = true, s1SawHold = false, s1SawDiss = false, s1SawEnd = false, s1Flash = false;
            int s1Layers = 0; string s1Pre = R1241BuildVisible(inst2), s1SwapVis = "", capTimes = "";
            bool capSmoke = false, capSwap = false, capHold = false, capFade = false;
            int g2 = 0;
            while (g2++ < 900)
            {
                yield return null;
                float el2 = 0f, rm2 = 0f, cv2 = 0f; bool sw2 = false; int dl2 = 0; string ph2 = ""; Bounds cb3 = new Bounds(), vb3 = new Bounds();
                bool act = R1236ConstructionSmoke.DebugActive(inst2) && R1236ConstructionSmoke.TryDebug(inst2, out el2, out rm2, out cv2, out sw2, out dl2, out ph2, out cb3, out vb3);
                if (!act) { s1SawEnd = true; s1TEnd = Time.unscaledTime; break; }
                s1Last = el2; s1LastCover = cv2;
                bool ct = R1241BuildContains(cb3, vb3, 0.02f);
                string visN = R1241BuildVisible(inst2);
                if (!sw2) { s1Pre = visN; if (visN.StartsWith("main:")) s1Flash = true; }
                if (sw2 && s1Swap < 0f) { s1Swap = el2; s1Cover = cv2; s1Contains = ct; s1Layers = dl2; s1SwapVis = visN; s1TSwap = Time.unscaledTime; }
                if (ph2 == "hold") { s1SawHold = true; if (!ct) s1HoldAll = false; }
                if (ph2 == "dissipate") s1SawDiss = true;
                singleRows.Add(R1241BuildFrameRow(inst2, b2, R1241BuildXpTotal(e), null));
                if (!capSmoke && !sw2 && el2 >= 0.48f) { capSmoke = true; capTimes += "smoke=" + el2.ToString("0.00", inv) + ";"; yield return ShotWin("construction_smoke_060.png"); }
                if (!capSwap && sw2) { capSwap = true; capTimes += "swap=" + el2.ToString("0.00", inv) + ";"; yield return ShotWin("construction_swap_065.png"); }
                if (!capHold && ph2 == "hold" && el2 >= 1.12f) { capHold = true; capTimes += "hold=" + el2.ToString("0.00", inv) + ";"; yield return ShotWin("construction_hold_120.png"); }
                if (!capFade && ph2 == "dissipate" && el2 >= 2.25f) { capFade = true; capTimes += "fade=" + el2.ToString("0.00", inv) + ";"; yield return ShotWin("construction_fade_240.png"); }
            }
            yield return null;
            capTimes += "done=" + s1Last.ToString("0.00", inv) + ";";
            yield return ShotWin("construction_done.png");
            bool dustGone1 = GameObject.Find("[R1236Smoke]") == null;
            string visWant2 = b2.state == 1 ? "main:" + main2 : "stage:" + R1241BuildStageName(inst2, b2, b2.build_stage);
            bool visStage1 = R1241BuildVisible(inst2) == visWant2 && (b2.state == 1 ? (mainSr2 != null && mainSr2.enabled) : (R1241BuildStageChild(inst2) && mainSr2 != null && !mainSr2.enabled));
            Check("r1241 construction 2 single step 1x timing phases", s1Swap > 0.58f && s1Swap < 0.72f && s1SawHold && s1SawDiss && s1SawEnd && s1Last >= 2.95f && s1Last <= 3.12f && s1LastCover < 0.2f,
                "swap=" + s1Swap.ToString("0.000", inv) + " end=" + s1Last.ToString("0.000", inv) + " lastCover=" + s1LastCover.ToString("0.00", inv) + " hold=" + s1SawHold + " diss=" + s1SawDiss + " caps=" + capTimes);
            Check("r1241 construction 2 swap covered and switches to next stage", s1Cover >= 0.99f && s1Contains && s1HoldAll && s1Layers >= 1 && !s1Flash && s1Pre == "stage:" + st0_2 && s1SwapVis == visWant2 && visStage1 && dustGone1,
                "cover=" + s1Cover.ToString("0.00", inv) + " contains=" + s1Contains + " layers=" + s1Layers + " pre=" + s1Pre + " swap=" + s1SwapVis + " want=" + visWant2 + " flash=" + s1Flash + " now=" + R1241BuildVisible(inst2) + " dustGone=" + dustGone1);
            Check("r1241 construction 2 single step no xp yet", Math.Abs(R1241BuildXpTotal(e) - xpB2Before) < 1e-6, "xpΔ=" + (R1241BuildXpTotal(e) - xpB2Before).ToString("0.###", inv));
            timingRows.Add("single_1x,harbor_hut," + R1236ConstructionSmoke.PlayCount(inst2) + "," + s1Swap.ToString("0.000", inv) + "," + s1Last.ToString("0.000", inv) + ","
                + (s1TSwap > 0f ? (s1TSwap - tTap2a).ToString("0.000", inv) : "") + "," + (s1TEnd > 0f ? (s1TEnd - tTap2a).ToString("0.000", inv) : "") + ","
                + s1Cover.ToString("0.000", inv) + "," + ((s1Contains && s1HoldAll) ? "1" : "0") + "," + s1Layers + "," + xpB2Before.ToString("0.00", inv) + "," + R1241BuildXpTotal(e).ToString("0.00", inv) + ",");

            // 2 号楼第二步：0x 暂停冻结，恢复后完成
            double xpPauseBefore = R1241BuildXpTotal(e);
            float tPauseTap = Time.unscaledTime;
            yield return R1241BuildQuickTap(body2, 102);
            bool completedOnTap2 = b2.state == 1 && b2.build_stage == b2.build_stages;
            float pw = Time.unscaledTime;
            while (Time.unscaledTime - pw < 2f)
            {
                float el4, rm4, cv4; bool sw4; int dl4; string ph4; Bounds cb5, vb5;
                if (!R1236ConstructionSmoke.TryDebug(inst2, out el4, out rm4, out cv4, out sw4, out dl4, out ph4, out cb5, out vb5)) break;
                if (el4 >= 0.22f) break;
                yield return null;
            }
            R1241BuildSpeed(0);
            yield return null;
            float elF0, rmF0, cvF0; bool swF0; int dlF0; string phF0; Bounds cbF0, vbF0;
            bool actF0 = R1236ConstructionSmoke.TryDebug(inst2, out elF0, out rmF0, out cvF0, out swF0, out dlF0, out phF0, out cbF0, out vbF0);
            float rt0 = Time.unscaledTime;
            yield return WaitReal(0.5f);
            float elF1, rmF1, cvF1; bool swF1; int dlF1; string phF1; Bounds cbF1, vbF1;
            bool actF1 = R1236ConstructionSmoke.TryDebug(inst2, out elF1, out rmF1, out cvF1, out swF1, out dlF1, out phF1, out cbF1, out vbF1);
            float rtDelta = Time.unscaledTime - rt0;
            Check("r1241 construction pause 0x freezes dust while real time runs", completedOnTap2 && actF0 && actF1 && Mathf.Abs(elF1 - elF0) < 0.02f && elF0 > 0.18f && elF0 < 0.6f && !swF1 && rtDelta > 0.45f && R5TimeControl.Scale == 0f,
                "completed=" + completedOnTap2 + " elapsed=" + elF0.ToString("0.000", inv) + "→" + elF1.ToString("0.000", inv) + " real=" + rtDelta.ToString("0.000", inv) + " swap=" + swF1 + " scale=" + R5TimeControl.Scale);
            R1241BuildSpeed(1);
            yield return null;
            float s3Swap = -1f, s3Cover = -1f, s3Last = 0f, s3LastCover = 0f, s3TSwap = -1f, s3TEnd = -1f;
            bool s3SawHold = false, s3SawDiss = false, s3End = false, s3HoldAll = true, s3Contains = false, s3Flash = false;
            int s3Layers = 0; string s3Pre = R1241BuildVisible(inst2), s3SwapVis = "";
            int g4 = 0;
            while (g4++ < 900)
            {
                yield return null;
                float el5 = 0f, rm5 = 0f, cv5 = 0f; bool sw5 = false; int dl5 = 0; string ph5 = ""; Bounds cb6 = new Bounds(), vb6 = new Bounds();
                bool act = R1236ConstructionSmoke.DebugActive(inst2) && R1236ConstructionSmoke.TryDebug(inst2, out el5, out rm5, out cv5, out sw5, out dl5, out ph5, out cb6, out vb6);
                if (!act) { s3End = true; s3TEnd = Time.unscaledTime; break; }
                s3Last = el5; s3LastCover = cv5;
                bool ct = R1241BuildContains(cb6, vb6, 0.02f);
                string visN = R1241BuildVisible(inst2);
                if (!sw5) { s3Pre = visN; if (visN.StartsWith("main:")) s3Flash = true; }
                if (sw5 && s3Swap < 0f) { s3Swap = el5; s3Cover = cv5; s3Contains = ct; s3Layers = dl5; s3SwapVis = visN; s3TSwap = Time.unscaledTime; }
                if (ph5 == "hold") { s3SawHold = true; if (!ct) s3HoldAll = false; }
                if (ph5 == "dissipate") s3SawDiss = true;
            }
            string visFinal2 = R1241BuildVisible(inst2);
            string visWantEnd2 = b2.state == 1 ? "main:" + R1241BuildMainName(inst2) : "stage:" + R1241BuildStageName(inst2, b2, b2.build_stage);
            double xpPauseEnd = R1241BuildXpTotal(e);
            Check("r1241 construction resume finishes 3s sim shows final sprite", s3Swap > 0.58f && s3Swap < 0.74f && s3SawHold && s3SawDiss && s3End && s3Last >= 2.95f && s3Last <= 3.14f && s3LastCover < 0.2f
                && !s3Flash && s3Pre == "stage:" + st1_2 && s3SwapVis == visWantEnd2 && visFinal2 == visWantEnd2 && b2.state == 1,
                "swap=" + s3Swap.ToString("0.000", inv) + " end=" + s3Last.ToString("0.000", inv) + " pre=" + s3Pre + " swap=" + s3SwapVis + " final=" + visFinal2 + " want=" + visWantEnd2 + " flash=" + s3Flash + " lastCover=" + s3LastCover.ToString("0.00", inv));
            Check("r1241 construction pause finish covered xp once", s3Cover >= 0.99f && s3Contains && s3HoldAll && s3Layers >= 1 && Math.Abs((xpPauseEnd - xpPauseBefore) - e.Prog.xp_build_complete) < 1e-6,
                "cover=" + s3Cover.ToString("0.00", inv) + " contains=" + s3Contains + " layers=" + s3Layers + " xpΔ=" + (xpPauseEnd - xpPauseBefore).ToString("0.###", inv) + " want=" + e.Prog.xp_build_complete.ToString("0.###", inv));
            timingRows.Add("pause,harbor_hut," + R1236ConstructionSmoke.PlayCount(inst2) + "," + s3Swap.ToString("0.000", inv) + "," + s3Last.ToString("0.000", inv) + ","
                + (s3TSwap > 0f ? (s3TSwap - tPauseTap).ToString("0.000", inv) : "") + "," + (s3TEnd > 0f ? (s3TEnd - tPauseTap).ToString("0.000", inv) : "") + ","
                + s3Cover.ToString("0.000", inv) + "," + ((s3Contains && s3HoldAll) ? "1" : "0") + "," + s3Layers + "," + xpPauseBefore.ToString("0.00", inv) + "," + xpPauseEnd.ToString("0.00", inv) + ",");
            yield return ShotWin("construction_final.png");
            yield return null;
            Check("r1241 construction 2 final dust cleared", GameObject.Find("[R1236Smoke]") == null && !R1241BuildStageChild(inst2), "");

            // ---- 宽楼 2x 速度：三秒按模拟时间，烟尘多层覆盖
            string wideBid = "";
            BuildingData wideData = null;
            var wideList = new List<string>();
            try
            {
                List<object> wbl = EconomyR3Api.BuildableList();
                for (int bi = 0; bi < wbl.Count; bi++)
                {
                    Dictionary<string, object> wd0 = wbl[bi] as Dictionary<string, object>;
                    if (wd0 == null) continue;
                    int ww = J.Int(wd0, "w"), wh = J.Int(wd0, "h");
                    if (ww == wh) continue;
                    string wcat = J.Str(wd0, "cat");
                    if (wcat != "residence" && wcat != "commerce") continue;
                    if (!J.Bool(wd0, "unlocked", true)) continue;
                    string wid = J.Str(wd0, "id");
                    if (string.IsNullOrEmpty(wid) || wideList.Contains(wid)) continue;
                    if (ww > wh) wideList.Insert(0, wid); else wideList.Add(wid);
                }
            }
            catch { }
            wideList.AddRange(new[] { "garden_cabin", "bakery", "stall" });
            string[] wideCands = wideList.ToArray();
            for (int wi = 0; wi < wideCands.Length; wi++)
            {
                string cand = wideCands[wi];
                BuildingData wd = R5Data.DataFor(cand, false);
                if (wd == null) continue;
                if (e.funds + 1e-6 < R5Data.UnitCost(wd) + 0.01) continue;
                int catW, cardW;
                if (!F9FindCard(cand, R5Data.IsNgPlus(), out catW, out cardW)) continue;
                int tx, ty;
                if (!R123FindCell(wd, 0, false, out tx, out ty)) continue;
                wideBid = cand; wideData = wd;
                if (wd.width != wd.height) break;
            }
            Check("r1241 construction wide building available", wideData != null, "bid=" + wideBid + " funds=" + e.funds.ToString("0.##", inv));
            if (wideData != null)
            {
                yield return R1241BuildPlace(wideBid);
                int uidW = r1241BuildPlacedUid;
                ER3Building bw = null; BuildingInstance instW = null;
                if (uidW > 0 && e.by_uid.TryGetValue(uidW, out bw)) instW = r3.InstanceForUid(uidW);
                Check("r1241 construction wide placed", instW != null && uidW != uid1 && uidW != uid2, r1241BuildPlaceDiag);
                if (instW != null)
                {
                    string stW0 = R1241BuildStageName(instW, bw, 0);
                    string stW1 = R1241BuildStageName(instW, bw, 1);
                    string visWFirst = R1241BuildVisible(instW);
                    SpriteRenderer mW = instW.GetComponent<SpriteRenderer>();
                    Check("r1241 construction wide first frame is site", R1241BuildStageChild(instW) && mW != null && !mW.enabled && visWFirst == "stage:" + stW0 && bw.state == 0 && !R1236HasChild(instW, "Scaffold"),
                        "vis=" + visWFirst + " want=stage:" + stW0 + " state=" + bw.state + " stage=" + bw.build_stage + "/" + bw.build_stages);
                    yield return R1241BuildClickSpeed(2);
                    yield return null;
                    Check("r1241 construction speed button 2x", R5TimeControl.SpeedIndex == 2 && Mathf.Abs(R5TimeControl.Scale - 2f) < 1e-4f, "idx=" + R5TimeControl.SpeedIndex + " scale=" + R5TimeControl.Scale);
                    yield return WaitReal(0.2f);
                    Vector2 bodyW;
                    bool bodyOkW = R123BodyPointFor(instW, bw, out bodyW);
                    Check("r1241 construction wide body point", bodyOkW, bodyW.ToString());
                    double xpWBefore = R1241BuildXpTotal(e);
                    float tWStart = Time.unscaledTime;
                    yield return R1241BuildQuickTap(bodyW, 104);
                    float wSwap = -1f, wCover = -1f, wLast = 0f, wLastCover = 0f, wTSwap = -1f, wTEnd = -1f, wAspect = 0f, wVbW = 0f, wVbH = 0f;
                    bool wContains = false, wHoldAll = true, wEnd = false, wCapWide = false, wFlash = false;
                    int wLayers = 0; string wPre = R1241BuildVisible(instW), wSwapVis = "";
                    var wideRows = new List<string> { frameHead };
                    int g5 = 0;
                    while (g5++ < 600)
                    {
                        yield return null;
                        float el6 = 0f, rm6 = 0f, cv6 = 0f; bool sw6 = false; int dl6 = 0; string ph6 = ""; Bounds cb7 = new Bounds(), vb7 = new Bounds();
                        bool act = R1236ConstructionSmoke.DebugActive(instW) && R1236ConstructionSmoke.TryDebug(instW, out el6, out rm6, out cv6, out sw6, out dl6, out ph6, out cb7, out vb7);
                        if (!act) { wEnd = true; wTEnd = Time.unscaledTime; break; }
                        wLast = el6; wLastCover = cv6;
                        bool ct = R1241BuildContains(cb7, vb7, 0.02f);
                        string visN = R1241BuildVisible(instW);
                        if (!sw6) { wPre = visN; if (visN.StartsWith("main:")) wFlash = true; }
                        if (sw6 && wSwap < 0f)
                        {
                            wSwap = el6; wCover = cv6; wContains = ct; wLayers = dl6; wTSwap = Time.unscaledTime; wSwapVis = visN;
                            wVbW = vb7.size.x; wVbH = vb7.size.y; wAspect = vb7.size.y > 0.01f ? vb7.size.x / vb7.size.y : 0f;
                        }
                        if (ph6 == "hold" && !ct) wHoldAll = false;
                        wideRows.Add(R1241BuildFrameRow(instW, bw, R1241BuildXpTotal(e), null));
                        if (!wCapWide && sw6) { wCapWide = true; yield return ShotWin("construction_wide_swap.png"); }
                    }
                    double xpWAfter = R1241BuildXpTotal(e);
                    float wEndWall = wTEnd > 0f ? wTEnd - tWStart : -1f;
                    float wSwapWall = wTSwap > 0f ? wTSwap - tWStart : -1f;
                    string wSwapWant = bw.state == 1 ? "main:" + R1241BuildMainName(instW) : "stage:" + R1241BuildStageName(instW, bw, bw.build_stage);
                    Check("r1241 construction 2x speed keeps 3s sim timing", wSwap > 0.58f && wSwap < 0.72f && wEnd && wLast >= 2.95f && wLast <= 3.15f && wLastCover < 0.2f && wSwapWall > 0.18f && wSwapWall < 0.7f && wEndWall > 1.1f && wEndWall < 2.5f,
                        "bid=" + wideBid + " swapSim=" + wSwap.ToString("0.000", inv) + " endSim=" + wLast.ToString("0.000", inv) + " swapWall=" + wSwapWall.ToString("0.000", inv) + " endWall=" + wEndWall.ToString("0.000", inv) + " lastCover=" + wLastCover.ToString("0.00", inv));
                    if (wAspect > 1.3f)
                        Check("r1241 construction wide building multi-layer dust covers bounds", wCover >= 0.99f && wContains && wHoldAll && wLayers >= 2 && !wFlash && wPre == "stage:" + stW0 && wSwapVis == wSwapWant,
                            "bid=" + wideBid + " aspect=" + wAspect.ToString("0.00", inv) + " vb=" + wVbW.ToString("0.00", inv) + "x" + wVbH.ToString("0.00", inv) + " layers=" + wLayers + " cover=" + wCover.ToString("0.00", inv) + " contains=" + wContains + " holdAll=" + wHoldAll + " pre=" + wPre + " swap=" + wSwapVis + " want=" + wSwapWant);
                    else
                        Check("r1241 construction wide building dust covers bounds", wSwap > 0.58f && wCover >= 0.99f && wContains && wHoldAll && wLayers >= 1 && !wFlash && wPre == "stage:" + stW0 && wSwapVis == wSwapWant,
                            "bid=" + wideBid + " aspect=" + wAspect.ToString("0.00", inv) + " vb=" + wVbW.ToString("0.00", inv) + "x" + wVbH.ToString("0.00", inv) + " layers=" + wLayers + " cover=" + wCover.ToString("0.00", inv) + " contains=" + wContains + " holdAll=" + wHoldAll + " pre=" + wPre + " swap=" + wSwapVis + " want=" + wSwapWant);
                    timingRows.Add("wide_2x," + wideBid + "," + R1236ConstructionSmoke.PlayCount(instW) + "," + wSwap.ToString("0.000", inv) + "," + wLast.ToString("0.000", inv) + ","
                        + wSwapWall.ToString("0.000", inv) + "," + wEndWall.ToString("0.000", inv) + "," + wCover.ToString("0.000", inv) + "," + ((wContains && wHoldAll) ? "1" : "0") + "," + wLayers + ","
                        + xpWBefore.ToString("0.00", inv) + "," + xpWAfter.ToString("0.00", inv) + ",");
                    try { File.WriteAllText(Path.Combine(outDir, "construction_wide_frames.csv"), string.Join("\n", wideRows.ToArray()) + "\n", new UTF8Encoding(false)); } catch { }
                }
            }
            R1241BuildSpeed(1);
            try
            {
                File.WriteAllText(Path.Combine(outDir, "construction_frames.csv"), string.Join("\n", frameRows.ToArray()) + "\n", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(outDir, "construction_single_frames.csv"), string.Join("\n", singleRows.ToArray()) + "\n", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(outDir, "construction_timings.csv"), string.Join("\n", timingRows.ToArray()) + "\n", new UTF8Encoding(false));
            }
            catch (Exception ex) { Check("r1241 construction csv written", false, ex.Message); }
            Debug.Log("[R1241Construction] done frames=" + frameRows.Count + " single=" + singleRows.Count + " timings=" + timingRows.Count);
        }
    }
}
