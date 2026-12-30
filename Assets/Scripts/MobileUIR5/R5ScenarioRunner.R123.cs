using System.Collections;
using System.Collections.Generic;
using System.IO;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileUIR5
{
    // R12.3 real-player placement / two-phase road driver.
    public partial class R5ScenarioRunner
    {
        private bool r123TutPilotOk;
        private string r123TutLastErr = "";
        private string r123TutPhases = "";
        private int r123TutUiActions;
        private double r123TutResIncome;
        private double r123TutShopIncome;

        private Vector2 R123ViewportCenterPx()
        {
            return ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.5f));
        }

        private Vector3 R123FootprintWorldCenter(int x, int y, int w, int h)
        {
            GridSystem g = ui.Grid;
            Vector3 p0 = g.GetWorldPosition(x, y);
            Vector3 ex = g.GetWorldPosition(x + 1, y) - p0;
            Vector3 ey = g.GetWorldPosition(x, y + 1) - p0;
            return p0 + ex * (w * 0.5f) + ey * (h * 0.5f);
        }

        private Vector2 R123FootprintCenterPx(int x, int y, int w, int h)
        {
            Vector3 s = cam.WorldToScreenPoint(R123FootprintWorldCenter(x, y, w, h));
            return new Vector2(s.x, s.y);
        }

        private Vector2Int R123CenterCell()
        {
            Vector2Int c;
            ui.bm.TryGetCenterPlacementCell(R123ViewportCenterPx(), out c);
            return c;
        }

        private IEnumerator R123PanToCell(int x, int y, int w, int h, System.Func<bool> done, float timeout = 6f)
        {
            R1235NotePan();
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < timeout)
            {
                if (done != null && done()) yield break;
                Vector2 center = R123ViewportCenterPx();
                Vector2 target = R123FootprintCenterPx(x, y, w, h);
                Vector2 delta = center - target;
                float minDelta = Mathf.Max(30f, R5Touch.MoveSlop() * 1.6f);
                if (delta.magnitude < minDelta)
                {
                    Vector3 tw = R123FootprintWorldCenter(x, y, w, h);
                    Vector3 cw;
                    if (ui.CameraCtrl != null && GroundPicker.TryScreenToGround(cam, center, out cw))
                        ui.CameraCtrl.ExternalPanByWorld(new Vector3(tw.x - cw.x, tw.y - cw.y, 0f));
                    yield return null;
                    yield return null;
                    if (done != null && done()) yield break;
                    if ((center - R123FootprintCenterPx(x, y, w, h)).magnitude < 1.5f) { yield return null; yield break; }
                    continue;
                }
                float maxMag = 0.42f * Mathf.Min(Screen.width, Screen.height);
                if (delta.magnitude > maxMag) delta = delta.normalized * maxMag;
                Vector2 from = center;
                if (ui.touch.IsOverUi(from))
                {
                    Vector2 bp;
                    if (FindBlankPoint(out bp)) from = bp;
                }
                Vector2 to = from + delta;
                ui.touch.InjectDown(77, from);
                yield return null;
                for (int i = 1; i <= 6; i++)
                {
                    ui.touch.InjectMove(77, Vector2.Lerp(from, to, i / 6f));
                    yield return null;
                }
                ui.touch.InjectUp(77, to);
                yield return null;
                yield return null;
            }
        }

        private IEnumerator R123InjectDrag(Vector2 from, Vector2 delta, int id)
        {
            Vector2 to = from + delta;
            ui.touch.InjectDown(id, from);
            yield return null;
            for (int i = 1; i <= 6; i++)
            {
                ui.touch.InjectMove(id, Vector2.Lerp(from, to, i / 6f));
                yield return null;
            }
            ui.touch.InjectUp(id, to);
            yield return null;
            yield return null;
        }

        private bool R123ClickAction(string which)
        {
            Vector2 c;
            if (!ui.placement.TryGetActionCenterSafe(which, out c)) return false;
            return ClickSafe("r123-" + which, c);
        }

        private IEnumerator R123RotateTo(int rot)
        {
            for (int i = 0; i < 3; i++)
            {
                if ((ui.bm.PreviewOrientation & 1) == (rot & 1)) yield break;
                Vector2 rc;
                if (!ui.placement.RotateVisible || !ui.placement.TryGetRotateCenterSafe(out rc)) yield break;
                ClickSafe("r123-rotate", rc);
                yield return null;
                yield return null;
            }
        }

        private IEnumerator R123StartCard(string bid)
        {
            ui.touch.InjectMode = true;
            if (!ui.catalog.IsOpen)
            {
                Vector2 bc;
                if (BoundsCenter("action.build", out bc)) ClickSafe("r123-build", bc);
                yield return WaitReal(0.45f);
            }
            if (!ui.catalog.IsOpen)
            {
                ui.catalog.Open();
                yield return WaitReal(0.35f);
            }
            yield return F9GotoCard(bid, R5Data.IsNgPlus());
            if (f9CardOk && ui.catalog.TryGetCardCenterSafe(f9CardIdx, out Vector2 cc))
            {
                ClickSafe("r123-card-" + bid, cc);
                yield return WaitReal(0.4f);
            }
        }

        private IEnumerator R123CleanupPlacement()
        {
            for (int i = 0; i < 4 && (ui.placement.CurrentMode != R5PlacementUi.Mode.None || GameManager.Instance.CurrentState != GameState.Normal); i++)
            {
                if (ui.placement.CurrentMode == R5PlacementUi.Mode.Road && ui.placement.RoadPhase == R123RoadPhase.End)
                    ui.placement.HandleBack();
                else
                    ui.placement.HandleBack();
                yield return WaitReal(0.2f);
            }
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.None || GameManager.Instance.CurrentState != GameState.Normal)
            {
                ui.FinishPlacement();
                yield return WaitReal(0.2f);
            }
            if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.25f); }
            ui.touch.InjectMode = true;
        }

        private bool R123FindCell(BuildingData data, int rot, bool edge, out int px, out int py, System.Func<int, int, bool> extra = null)
        {
            px = -1; py = -1;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (e == null || data == null) return false;
            Vector2Int fp = R56Storefront.Footprint(data, rot & 1);
            float fcx = e.map.fountainX + 5f, fcy = e.map.fountainY + 5f;
            float best = edge ? -1e9f : 1e9f;
            for (int y = 0; y <= e.h - fp.y; y++)
            {
                for (int x = 0; x <= e.w - fp.x; x++)
                {
                    if (!r3.CanPlaceBuildingRot(data, x, y, rot)) continue;
                    if (extra != null && !extra(x, y)) continue;
                    float score;
                    if (edge)
                    {
                        int de = Mathf.Min(Mathf.Min(x, y), Mathf.Min(e.w - (x + fp.x), e.h - (y + fp.y)));
                        score = -de;
                        if (score <= best) continue;
                    }
                    else
                    {
                        score = Mathf.Abs(x + fp.x * 0.5f - fcx) + Mathf.Abs(y + fp.y * 0.5f - fcy);
                        if (score >= best) continue;
                    }
                    best = score;
                    px = x; py = y;
                }
            }
            return px >= 0;
        }

        private bool R123FindRoadPlan(BuildingData road, out Vector2Int start, out Vector2Int end, out List<Vector2Int> path)
        {
            start = end = Vector2Int.zero;
            path = new List<Vector2Int>();
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (e == null || road == null) return false;
            int w = Mathf.Max(1, road.width), h = Mathf.Max(1, road.height);
            double unit = R5Data.UnitCost(road);
            float fcx = e.map.fountainX + 5f, fcy = e.map.fountainY + 5f;
            int[][] offs =
            {
                new[] { 2, 2 }, new[] { -2, 2 }, new[] { 2, -2 }, new[] { -2, -2 },
                new[] { 2, 0 }, new[] { 0, 2 }, new[] { -2, 0 }, new[] { 0, -2 },
                new[] { 1, 1 }, new[] { -1, 1 }, new[] { 1, -1 }, new[] { -1, -1 },
            };
            float best = 1e9f;
            var tmp = new List<Vector2Int>();
            for (int y = 2; y <= e.h - 2; y++)
            {
                for (int x = 2; x <= e.w - 2; x++)
                {
                    if (!r3.CanPlaceBuilding(road, x, y)) continue;
                    for (int k = 0; k < offs.Length; k++)
                    {
                        int ex = x + offs[k][0] * w, ey = y + offs[k][1] * h;
                        if (ex < 0 || ey < 0 || ex + w > e.w || ey + h > e.h) continue;
                        if (!r3.CanPlaceBuilding(road, ex, ey)) continue;
                        BuildManager.ComputeRoadPath(new Vector2Int(x, y), new Vector2Int(ex, ey), w, h, tmp);
                        bool ok = tmp.Count >= 2;
                        for (int i = 0; ok && i < tmp.Count; i++)
                        {
                            Vector2Int c = tmp[i];
                            if (c.x < 0 || c.y < 0 || c.x + w > e.w || c.y + h > e.h || !r3.CanPlaceBuilding(road, c.x, c.y)) ok = false;
                        }
                        if (!ok || e.funds + 1e-6 < tmp.Count * unit) continue;
                        int nz = offs[k][0] != 0 && offs[k][1] != 0 ? 0 : 1;
                        float score = Mathf.Abs(x - fcx) + Mathf.Abs(y - fcy) + nz * 1000f;
                        if (score < best)
                        {
                            best = score;
                            start = new Vector2Int(x, y);
                            end = new Vector2Int(ex, ey);
                            path = new List<Vector2Int>(tmp);
                        }
                        break;
                    }
                }
            }
            return path.Count > 0;
        }

        private IEnumerator RunR123Place()
        {
            yield return WaitActive();
            yield return StageTown();
            yield return WaitActive();
            yield return BeginRt(rtW, rtH);
            yield return WaitFrames(4);
            if (ui.dayIntro.Visible) ui.dayIntro.HideImmediate();
            yield return WaitReal(0.35f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            ui.touch.InjectMode = true;
            CameraController cc = ui.CameraCtrl;
            Vector2 center = R123ViewportCenterPx();

            // 1) card click -> centered preview, buttons above, rotate separate
            yield return R123StartCard("stall");
            Check("r123 place mode", ui.placement.CurrentMode == R5PlacementUi.Mode.Place && gm.CurrentState == GameState.Building);
            Check("r123 catalog closed on card", !ui.catalog.IsOpen);
            Check("r123 preview exists", ui.bm.HasPreview);
            Vector2Int c0 = R123CenterCell();
            Check("r123 preview centered", ui.bm.PreviewCell == c0);
            Vector3 wc0 = R123FootprintWorldCenter(ui.bm.PreviewCell.x, ui.bm.PreviewCell.y, ui.bm.PreviewFootprint.x, ui.bm.PreviewFootprint.y);
            float off0 = Vector2.Distance(cam.WorldToScreenPoint(wc0), center);
            Check("r123 footprint at viewport center off=" + off0.ToString("0.0"), off0 < 32f);
            Check("r123 buttons visible above", ui.placement.ConfirmVisible && ui.placement.CancelVisible);
            Vector2 cS, xS;
            ui.placement.TryGetActionCenterSafe("confirm", out cS);
            ui.placement.TryGetActionCenterSafe("cancel", out xS);
            Check("r123 confirm right of cancel", cS.x > xS.x + 10f);

            // 2) map drag pans camera, preview stays centered
            Vector2 camBefore = cc.ExternalPosition;
            yield return R123InjectDrag(center, new Vector2(-110f, 46f), 71);
            yield return WaitReal(0.15f);
            Check("r123 drag pans camera", Vector2.Distance(cc.ExternalPosition, camBefore) > 0.01f);
            Check("r123 drag keeps placement mode", ui.placement.CurrentMode == R5PlacementUi.Mode.Place && gm.CurrentState == GameState.Building && !ui.detail.IsOpen);
            Check("r123 drag keeps preview centered", ui.bm.PreviewCell == R123CenterCell());
            Check("r123 pointer released", ui.touch.PointerCount == 0);

            // 3) rotatable R56 shop: rotate button visible/separate, toggles orientation and swaps footprint
            yield return R123CleanupPlacement();
            yield return R123StartCard("fish_shop");
            Check("r123 rotate card mode", ui.placement.CurrentMode == R5PlacementUi.Mode.Place);
            Check("r123 rotate visible", ui.placement.RotateVisible);
            {
                Vector2 cS2, rS2;
                ui.placement.TryGetActionCenterSafe("confirm", out cS2);
                ui.placement.TryGetRotateCenterSafe(out rS2);
                Check("r123 rotate separate from confirm", Vector2.Distance(rS2, cS2) > 90f * ui.Meta.u * 0.8f);
            }
            Vector2Int fpR0 = ui.bm.PreviewFootprint;
            yield return R123RotateTo(1);
            Vector2Int fpR1 = ui.bm.PreviewFootprint;
            Check("r123 rotate button toggles", (ui.bm.PreviewOrientation & 1) == 1);
            // R56 商铺旋转切换朝向图（o0/o1），占地不变
            Check("r123 storefront rotate keeps footprint " + fpR0.x + "x" + fpR0.y + " -> " + fpR1.x + "x" + fpR1.y, fpR1 == fpR0);
            yield return R123RotateTo(0);
            Check("r123 rotate back", (ui.bm.PreviewOrientation & 1) == 0);
            yield return R123CleanupPlacement();

            // 4) sizes + real confirm: 1x1 lamp, 2x2 stall, 4x4 garden_cabin, 6x6 big_tree
            string[] placeBids = { "lamp", "stall", "garden_cabin", "big_tree" };
            for (int bi = 0; bi < placeBids.Length; bi++)
            {
                string bid = placeBids[bi];
                BuildingData data = R5Data.DataFor(bid, false);
                if (data == null) { Check("r123 size data " + bid, false); continue; }
                int tx, ty;
                bool found = R123FindCell(data, 0, false, out tx, out ty);
                Check("r123 cell found " + bid, found);
                if (!found) { yield return R123CleanupPlacement(); continue; }
                if (ui.placement.CurrentMode == R5PlacementUi.Mode.None) yield return R123StartCard(bid);
                else
                {
                    yield return R123CleanupPlacement();
                    yield return R123StartCard(bid);
                }
                Check("r123 mode " + bid, ui.placement.CurrentMode == R5PlacementUi.Mode.Place);
                yield return R123PanToCell(tx, ty, data.width, data.height,
                    () => ui.bm.HasPreview && ui.bm.PreviewCell.x == tx && ui.bm.PreviewCell.y == ty);
                Vector2Int fp = ui.bm.PreviewFootprint;
                bool sized = fp.x == data.width && fp.y == data.height;
                Check("r123 size " + bid + " fp=" + fp.x + "x" + fp.y, sized);
                Check("r123 valid " + bid + " cell=" + tx + "," + ty + " reason=" + ui.bm.PreviewDenyReason, ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable);
                int countBefore = CountBuildings(bid);
                double fundsBefore = R5Data.Funds();
                float ft = Time.unscaledTime;
                bool clicked = R123ClickAction("confirm");
                yield return WaitReal(0.45f);
                bool placed = CountBuildings(bid) == countBefore + 1;
                double delta = R5Data.Funds() - fundsBefore;
                bool charged = Mathf.Abs((float)(delta + R5Data.UnitCost(data))) <= (float)FundsTol(Time.unscaledTime - ft) + 0.05f;
                Check("r123 confirm placed " + bid + " clicked=" + clicked + " toast=" + ui.LastToast, clicked && placed);
                Check("r123 charge " + bid, charged);
                Check("r123 exited " + bid, gm.CurrentState == GameState.Normal && ui.placement.CurrentMode == R5PlacementUi.Mode.None && !ui.bm.InBuildMode);
            }

            // 5) rotated rectangular R56 shop placement + cancel path
            {
                BuildingData data = R5Data.DataFor("fish_shop", false);
                if (data != null)
                {
                    yield return R123CleanupPlacement();
                    yield return R123StartCard("fish_shop");
                    Check("r123 rect mode", ui.placement.CurrentMode == R5PlacementUi.Mode.Place);
                    yield return R123RotateTo(1);
                    Vector2Int fp1 = ui.bm.PreviewFootprint;
                    int tx, ty;
                    bool found = R123FindCell(data, 1, false, out tx, out ty);
                    Check("r123 rect legal rotated cell", found);
                    if (found)
                    {
                        yield return R123PanToCell(tx, ty, fp1.x, fp1.y,
                            () => ui.bm.HasPreview && ui.bm.PreviewCell.x == tx && ui.bm.PreviewCell.y == ty);
                        Check("r123 rect rotated valid", ui.bm.PreviewCanBuild && ui.bm.PreviewFootprint == fp1);
                    }
                    double f0 = R5Data.Funds();
                    yield return R123CleanupPlacement();
                    Check("r123 rect cancel no charge", Mathf.Abs((float)(R5Data.Funds() - f0)) < 0.05f);
                }
            }

            // 6) zoom keeps preview centered
            {
                yield return R123CleanupPlacement();
                yield return R123StartCard("lamp");
                float baseSize = cc.ExternalOrthoSize;
                cc.ExternalZoom(Mathf.Clamp(baseSize * 0.8f, cc.MinZoomSize + 0.05f, cc.MaxZoomSize - 0.05f),
                    new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                yield return null; yield return null;
                Check("r123 zoom centered", ui.bm.HasPreview && ui.bm.PreviewCell == R123CenterCell());
                cc.ExternalZoom(baseSize, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                yield return null; yield return null;
                Check("r123 zoom restore centered", ui.bm.HasPreview && ui.bm.PreviewCell == R123CenterCell());
                yield return R123CleanupPlacement();
            }

            // 7) illegal plaza cell: disabled confirm, click no-op, cancel via X
            {
                yield return R123StartCard("stall");
                Vector2Int plaza = new Vector2Int(e.map.fountainX, e.map.fountainY);
                if (FountainZone.InteriorCells != null && FountainZone.InteriorCells.Length > 0) plaza = FountainZone.InteriorCells[0];
                BuildingData sd = R5Data.DataFor("stall", false);
                yield return R123PanToCell(plaza.x, plaza.y, sd.width, sd.height,
                    () => ui.bm.HasPreview && ui.bm.PreviewCell.x == plaza.x && ui.bm.PreviewCell.y == plaza.y, 6f);
                yield return null;
                Check("r123 plaza invalid cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " reason=" + ui.bm.PreviewDenyReason,
                    !ui.bm.PreviewCanBuild && !ui.placement.ConfirmInteractable && !string.IsNullOrEmpty(ui.placement.ReasonText));
                int cb = CountBuildings("stall");
                double fb = R5Data.Funds();
                R123ClickAction("confirm");
                yield return WaitReal(0.3f);
                Check("r123 plaza confirm disabled no-op", CountBuildings("stall") == cb && gm.CurrentState == GameState.Building && ui.placement.CurrentMode == R5PlacementUi.Mode.Place);
                Check("r123 plaza no charge", Mathf.Abs((float)(R5Data.Funds() - fb)) < 0.05f);

                // 8) insufficient funds disables confirm
                double savedFunds = e.funds;
                e.funds = 0;
                r3.SyncHud();
                yield return null; yield return null;
                Check("r123 no funds confirm disabled", !ui.bm.PreviewCanBuild && !ui.placement.ConfirmInteractable);
                R123ClickAction("confirm");
                yield return WaitReal(0.3f);
                Check("r123 no funds no placement", CountBuildings("stall") == cb && gm.CurrentState == GameState.Building);
                e.funds = savedFunds;
                r3.SyncHud();
                yield return null; yield return null;

                // cancel via X: no charge, exits, reopens catalog
                Vector2 xSafe;
                Check("r123 cancel visible", ui.placement.CancelVisible && ui.placement.TryGetActionCenterSafe("cancel", out xSafe));
                R123ClickAction("cancel");
                yield return WaitReal(0.45f);
                Check("r123 X cancel exits", gm.CurrentState == GameState.Normal && ui.placement.CurrentMode == R5PlacementUi.Mode.None);
                Check("r123 X cancel reopens catalog", ui.catalog.IsOpen);
                Check("r123 X cancel no charge", Mathf.Abs((float)(R5Data.Funds() - fb)) <= (float)FundsTol(2.5f));
                ui.catalog.Close();
                yield return WaitReal(0.25f);
            }

            // 9) Esc/back cancel exits placement + no detail; normal map ops restored
            {
                yield return R123StartCard("lamp");
                bool back = ui.HandleBack();
                yield return WaitReal(0.4f);
                Check("r123 back cancels placement", back && gm.CurrentState == GameState.Normal && ui.placement.CurrentMode == R5PlacementUi.Mode.None);
                if (ui.catalog.IsOpen) ui.catalog.Close();
                yield return WaitReal(0.25f);
                // normal map tap restored
                BuildingInstance anyInst = null; Vector2 anyPx = Vector2.zero;
                foreach (ER3Building b in e.buildings)
                {
                    if (b.is_road || b.is_gift) continue;
                    BuildingInstance bi = r3.InstanceForUid(b.uid);
                    if (bi == null) continue;
                    Renderer rr = bi.GetComponent<Renderer>();
                    Vector3 sp3 = cam.WorldToScreenPoint(rr != null ? rr.bounds.center : bi.transform.position + Vector3.up * 0.4f);
                    Vector2 sp = new Vector2(sp3.x, sp3.y);
                    if (sp3.z < 0f || ui.touch.IsOverUi(sp) || sp.x < 0.1f * Screen.width || sp.x > 0.9f * Screen.width || sp.y < 0.15f * Screen.height || sp.y > 0.85f * Screen.height) continue;
                    anyInst = bi; anyPx = sp; break;
                }
                if (anyInst != null)
                {
                    ui.touch.InjectDown(78, anyPx); yield return null;
                    ui.touch.InjectUp(78, anyPx); yield return WaitReal(0.45f);
                    Check("r123 normal tap opens detail after exit", ui.detail.IsOpen);
                    ui.detail.Close();
                    yield return WaitReal(0.25f);
                }
            }

            // 10) map edge cell reachable at viewport center
            {
                BuildingData lamp = R5Data.DataFor("lamp", false);
                int ex, ey;
                bool found = R123FindCell(lamp, 0, true, out ex, out ey);
                Check("r123 edge cell found " + ex + "," + ey, found);
                if (found)
                {
                    yield return R123CleanupPlacement();
                    yield return R123StartCard("lamp");
                    yield return R123PanToCell(ex, ey, lamp.width, lamp.height,
                        () => ui.bm.HasPreview && ui.bm.PreviewCell.x == ex && ui.bm.PreviewCell.y == ey, 8f);
                    yield return null;
                    Check("r123 edge cell centered got=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y,
                        ui.bm.HasPreview && ui.bm.PreviewCell.x == ex && ui.bm.PreviewCell.y == ey);
                    Check("r123 edge cell valid", ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable);
                    yield return R123CleanupPlacement();
                }
            }

            Check("r123 place pointers released", ui.touch.PointerCount == 0);
            yield return EndRt();
            ui.touch.InjectMode = false;
        }

        private bool R123PickCellNearRoad(BuildingData data, out int px, out int py)
        {
            px = py = -1;
            ER3Engine e = R5Data.Engine;
            if (e == null || data == null) return false;
            Vector2Int fp = R56Storefront.Footprint(data, 0);
            foreach (ER3Building b in e.buildings)
            {
                if (!b.is_road || !b.accessible) continue;
                int bx = b.x, by = b.y, bw = b.w, bh = b.h;
                if (R123FindCell(data, 0, false, out px, out py,
                    (x, y) => F9RectAdjacent(x, y, fp.x, fp.y, bx, by, bw, bh))) return true;
            }
            px = py = -1;
            return false;
        }

        private static double F9ManualTutorialIncome(ER3Engine e)
        {
            if (e == null) return 0;
            double sum = 0;
            foreach (ER3Building b in e.buildings)
                if (b.d != null && (b.d.cat == "residence" || b.d.cat == "commerce")) sum += b.income_total;
            return sum;
        }

        // R12.3.4 手动教程阶段4：只通过真实 UI 点击/拖动完成建房、施工、补货、营业、收取
        private IEnumerator F9ManualTutorialPilot(object handoff)
        {
            r123TutPilotOk = false; r123TutLastErr = ""; r123TutPhases = ""; r123TutUiActions = 0;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (e == null) { r123TutLastErr = "no engine"; yield break; }
            ui.touch.InjectMode = true;
            float t0 = Time.unscaledTime;
            string lastPhase = "";
            string lastErrLogged = "";
            while (Time.unscaledTime - t0 < 130f)
            {
                yield return null;
                handoff = F9Handoff();
                if (handoff == null || !PrologueBridge.TutorialActive) break;
                e = r3.engine;
                if (e == null) break;
                e.EnsureComputed();
                string phase = F9Prop(handoff, "ManualPhase") as string ?? "";
                int uid = F9IntProp(handoff, "ManualFocusUid");
                if (phase != lastPhase)
                {
                    lastPhase = phase;
                    r123TutPhases += (r123TutPhases.Length > 0 ? "," : "") + phase;
                    Debug.Log("[R123Tut] phase=" + phase + " uid=" + uid + " obj=" + (F9Prop(handoff, "ObjectiveText") as string ?? ""));
                }
                if (phase == "Done") break;
                if (phase == "PlaceHouse" || phase == "PlaceShop")
                {
                    string bid = phase == "PlaceHouse" ? "harbor_hut" : "stall";
                    BuildingData data = R5Data.DataFor(bid, false);
                    if (data == null) { r123TutLastErr = "no data " + bid; break; }
                    bool inPlace = ui.placement.CurrentMode != R5PlacementUi.Mode.None;
                    if (inPlace)
                    {
                        if (ui.placement.CurrentMode != R5PlacementUi.Mode.Place
                            || ui.bm.SelectedBuilding == null || ui.bm.SelectedBuilding.name != bid)
                        {
                            yield return R123CleanupPlacement();
                            continue;
                        }
                        int tx, ty;
                        if (!R123PickCellNearRoad(data, out tx, out ty))
                        {
                            r123TutLastErr = "no cell adjacent road for " + bid;
                            break;
                        }
                        Vector2Int fp = ui.bm.PreviewFootprint;
                        var target = new Vector2Int(tx, ty);
                        yield return R123PanToCell(tx, ty, fp.x, fp.y,
                            () => ui.bm.HasPreview && ui.bm.PreviewCell == target, 7f);
                        yield return null;
                        if (!ui.bm.PreviewCanBuild || !ui.placement.ConfirmInteractable)
                        {
                            r123TutLastErr = "preview invalid " + bid + "@" + tx + "," + ty + " got=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y
                                + " reason=" + ui.bm.PreviewDenyReason + " confirm=" + ui.placement.ConfirmInteractable;
                            break;
                        }
                        int before = e.buildings.Count;
                        r123TutUiActions++;
                        bool clicked = R123ClickAction("confirm");
                        yield return WaitReal(0.5f);
                        if (e.buildings.Count != before + 1)
                        {
                            r123TutLastErr = "confirm no effect " + bid + " clicked=" + clicked + " toast=" + ui.LastToast;
                            break;
                        }
                        Debug.Log("[R123Tut] placed " + bid + " at " + tx + "," + ty + " uid=" + e.buildings[e.buildings.Count - 1].uid);
                        continue;
                    }
                    if (!ui.catalog.IsOpen)
                    {
                        Vector2 bc;
                        if (!BoundsCenter("action.build", out bc))
                        {
                            if (ui.detail != null && ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
                            continue;
                        }
                        r123TutUiActions++;
                        ClickSafe("tut-build-" + bid, bc);
                        yield return WaitReal(0.45f);
                        continue;
                    }
                    yield return F9GotoCard(bid, false);
                    if (!f9CardOk) { r123TutLastErr = "card unreachable " + bid; break; }
                    Vector2 cc;
                    if (!ui.catalog.TryGetCardCenterSafe(f9CardIdx, out cc)) { r123TutLastErr = "no card center " + bid; break; }
                    r123TutUiActions++;
                    ClickSafe("tut-card-" + bid, cc);
                    yield return WaitReal(0.5f);
                    continue;
                }
                if (phase == "BuildHouse" || phase == "BuildShop" || phase == "Restock" || phase == "CollectHouse" || phase == "CollectShop" || phase == "ShopZero")
                {
                    string code = (phase == "BuildHouse" || phase == "BuildShop") ? "build"
                        : phase == "Restock" ? "restock" : "collect";
                    if (ui.statusOverlay != null
                        && ui.statusOverlay.TryGetSlot(uid, out _, out Vector2 slotSafe, out string slotCode)
                        && slotCode == code)
                    {
                        r123TutUiActions++;
                        bool clicked = ClickSafe("tut-" + code + "-" + uid, slotSafe);
                        Debug.Log("[R123Tut] click " + phase + " uid=" + uid + " code=" + code + " ui=" + clicked + " toast=" + ui.LastToast);
                        yield return WaitReal(0.4f);
                    }
                    else if (Time.unscaledTime - t0 > 90f && lastErrLogged != phase)
                    {
                        lastErrLogged = phase;
                        string codeNow = "";
                        if (ui.statusOverlay != null && ui.statusOverlay.TryGetSlot(uid, out _, out _, out string sc2)) codeNow = sc2;
                        Debug.Log("[R123Tut] wait slot phase=" + phase + " uid=" + uid + " want=" + code + " got=" + codeNow
                            + " hide=" + (ui.statusOverlay != null ? ui.statusOverlay.HideReason : "null"));
                    }
                    continue;
                }
                if (phase == "RoadFix" || phase == "HouseRoadFix" || phase == "ShopRoadFix")
                {
                    r123TutLastErr = "roadfix phase " + phase;
                    break;
                }
                yield return WaitReal(0.1f);
            }
            yield return WaitReal(0.2f);
            e = r3.engine;
            double resIn = 0, shopIn = 0;
            bool ready = false;
            if (e != null)
            {
                e.EnsureComputed();
                foreach (ER3Building b in e.buildings)
                {
                    if (b.d == null) continue;
                    if (b.d.cat == "residence") resIn += b.income_total;
                    if (b.d.cat == "commerce") shopIn += b.income_total;
                    if (b.bid == "harbor_hut" && b.state == 1) ready = true;
                }
            }
            r123TutResIncome = resIn;
            r123TutShopIncome = shopIn;
            r123TutPilotOk = !PrologueBridge.TutorialActive && ready && resIn > 0 && shopIn > 0;
            if (!r123TutPilotOk && string.IsNullOrEmpty(r123TutLastErr))
                r123TutLastErr = "active=" + PrologueBridge.TutorialActive + " resIn=" + resIn.ToString("0.###") + " shopIn=" + shopIn.ToString("0.###") + " phases=" + r123TutPhases;
            Debug.Log("[R123Tut] pilot done ok=" + r123TutPilotOk + " actions=" + r123TutUiActions + " res=" + resIn.ToString("0.###")
                + " shop=" + shopIn.ToString("0.###") + " phases=" + r123TutPhases + " err=" + r123TutLastErr);
        }

        private IEnumerator RunR123TutorialManual()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            float t0 = Time.realtimeSinceStartup;
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            F9Check("r123 tut manual pilot ok", r123TutPilotOk, "actions=" + r123TutUiActions + " phases=" + r123TutPhases + " err=" + r123TutLastErr);
            F9Check("r123 tut res income", r123TutResIncome > 0, "res=" + r123TutResIncome.ToString("0.###"));
            F9Check("r123 tut shop income", r123TutShopIncome > 0, "shop=" + r123TutShopIncome.ToString("0.###"));
            F9Check("r123 tut real ui actions", r123TutUiActions >= 10, "actions=" + r123TutUiActions);
            F9Check("r123 tut tutorial inactive", !PrologueBridge.TutorialActive && !PrologueBridge.SessionActive, "");
            F9Check("r123 tut town r5 active", ui != null && ui.Active && ui.HudVisible, "");
            CheckLegacyHidden();
            yield return WaitReal(0.4f);
            yield return ShotWin("r123_tutorial_done.png");

            // 退出教程后继续自由经营：真实点击再建一座农田并播种
            BuildingData farmData = R5Data.DataFor("farm", false);
            int before = e != null ? e.buildings.Count : 0;
            yield return R123StartCard("farm");
            F9Check("r123 tut freeplay card", ui.placement.CurrentMode == R5PlacementUi.Mode.Place, "mode=" + ui.placement.CurrentMode + " toast=" + ui.LastToast);
            if (ui.placement.CurrentMode == R5PlacementUi.Mode.Place && farmData != null)
            {
                int fx, fy;
                bool found = R123PickCellNearRoad(farmData, out fx, out fy);
                F9Check("r123 tut freeplay farm cell", found, fx + "," + fy + " road=" + (e != null && e.buildings.Exists(b => b.is_road && b.accessible)));
                if (found)
                {
                    Vector2Int fp = ui.bm.PreviewFootprint;
                    var target = new Vector2Int(fx, fy);
                    yield return R123PanToCell(fx, fy, fp.x, fp.y,
                        () => ui.bm.HasPreview && ui.bm.PreviewCell == target, 7f);
                    yield return null;
                    F9Check("r123 tut freeplay preview valid", ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable,
                        "cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " reason=" + ui.bm.PreviewDenyReason);
                    if (ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable)
                    {
                        R123ClickAction("confirm");
                        yield return WaitReal(0.5f);
                    }
                }
                else yield return R123CleanupPlacement();
            }
            e = r3 != null ? r3.engine : null;
            F9Check("r123 tut freeplay placed farm", e != null && e.buildings.Count == before + 1 && e.buildings.Exists(b => b.bid == "farm"),
                "before=" + before + " after=" + (e != null ? e.buildings.Count : -1) + " toast=" + ui.LastToast);
            // 农田种子可用后点播种图标（真实图标点击）
            if (e != null)
            {
                ER3Building farmB = null;
                foreach (ER3Building b in e.buildings) if (b.bid == "farm") { farmB = b; break; }
                if (farmB != null)
                {
                    float wt = Time.unscaledTime;
                    bool sowed = false;
                    while (Time.unscaledTime - wt < 15f)
                    {
                        yield return null;
                        if (ui.statusOverlay != null && ui.statusOverlay.TryGetSlot(farmB.uid, out _, out Vector2 sc, out string code) && code == "sow")
                        {
                            ClickSafe("r123-freeplay-sow", sc);
                            yield return WaitReal(0.45f);
                            sowed = farmB.state == 1 && !string.IsNullOrEmpty(farmB.crop) && farmB.next_yield > 0;
                            break;
                        }
                    }
                    F9Check("r123 tut freeplay farm sowed", sowed, "state=" + farmB.state + " crop=" + farmB.crop + " next=" + farmB.next_yield);
                }
            }
            yield return WaitReal(0.3f);
            yield return ShotWin("r123_tutorial_freeplay.png");
            F9Check("r123 tut elapsed reasonable", Time.realtimeSinceStartup - t0 < 180f, "elapsed=" + (Time.realtimeSinceStartup - t0).ToString("0.0"));
            Debug.Log("[R123Tut] done elapsed=" + (Time.realtimeSinceStartup - t0).ToString("0.0"));
        }

        private bool r123ReloadOk;
        private string r123TapWhy = "";
        private IEnumerator R123WaitCond(System.Func<bool> cond, float timeout)
        {
            float t = 0f, lastIntroClick = -9f;
            while (t < timeout)
            {
                if (cond != null && cond()) yield break;
                R5MobileUI u = R5MobileUI.Instance;
                if (u != null && u.dayIntro != null && u.dayIntro.Visible && u.dayIntro.Elapsed > 0.35f && Time.unscaledTime - lastIntroClick > 0.4f)
                {
                    lastIntroClick = Time.unscaledTime;
                    ClickPx("r123-e2e-intro", new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator R123SetSpeed(int idx)
        {
            for (int i = 0; i < 5 && ui != null && ui.SpeedIndex != idx; i++)
            {
                Vector2 sp;
                if (!TopButtonLocal(1, out sp)) yield break;
                ClickSafe("r123-speed-" + idx, sp);
                yield return WaitReal(0.18f);
            }
        }

        private IEnumerator R123SaveReload(string label)
        {
            r123ReloadOk = false;
            GameManager g0 = GameManager.Instance;
            if (g0 == null || g0.CurrentState != GameState.Normal) { Debug.Log("[R123E2E] reload skip bad state " + label); yield break; }
            g0.SaveGameState();
            SceneManager.LoadScene("MainMenu_Waterline");
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 20f);
            yield return WaitReal(0.8f);
            object mc = F9FindComp("WaterlineMenuController");
            bool cont = F9BoolProp(mc, "ContinueVisible");
            if (mc != null && cont) F9Call(mc, "ClickButton", 0);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null
                && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                && GameManager.Instance.CurrentState == GameState.Normal, 30f);
            cam = Camera.main;
            yield return WaitActive(15f);
            ui.touch.InjectMode = true;
            yield return R123WaitCond(() =>
            {
                R5MobileUI u = R5MobileUI.Instance;
                GameManager g = GameManager.Instance;
                return g != null && u != null && u.Active && u.HudVisible && g.CurrentState == GameState.Normal && !u.dayIntro.Visible;
            }, 12f);
            if (ui != null)
            {
                float ft = 0f;
                while (ft < 6f)
                {
                    string hit = UiHitName(ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.5f))) ?? "";
                    if (!hit.Contains("FadeScreen")) break;
                    ft += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            r123ReloadOk = cont && SceneManager.GetActiveScene().name == "SampleScene"
                && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null;
            Debug.Log("[R123E2E] reload " + label + " ok=" + r123ReloadOk + " day=" + (GameManager.Instance != null ? GameManager.Instance.day : -1));
        }

        private bool R123SlotSafe(int uid, string code, out Vector2 safeCenter, out string gotCode)
        {
            safeCenter = Vector2.zero; gotCode = "";
            R5MobileUI u = R5MobileUI.Instance;
            if (u == null || u.statusOverlay == null) return false;
            if (!u.statusOverlay.TryGetSlot(uid, out _, out safeCenter, out gotCode)) return false;
            return string.IsNullOrEmpty(code) || gotCode == code;
        }

        private IEnumerator R123WaitSlotSafe(int uid, string code, float timeout, System.Action<Vector2, string> onReady)
        {
            float t = 0f, lastIntro = -9f;
            while (t < timeout)
            {
                Vector2 sc; string got;
                R5MobileUI u = R5MobileUI.Instance;
                if (u != null && u.dayIntro != null && u.dayIntro.Visible)
                {
                    if (u.dayIntro.Elapsed > 0.35f && Time.unscaledTime - lastIntro > 0.4f)
                    {
                        lastIntro = Time.unscaledTime;
                        ClickPx("r123-waitslot-intro", new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                    }
                    t += Time.unscaledDeltaTime;
                    yield return null;
                    continue;
                }
                if (R123SlotSafe(uid, code, out sc, out got)) { onReady(sc, got); yield break; }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            onReady(Vector2.zero, "");
        }

        private IEnumerator R123ClickSlotWait(int uid, string code, float timeout)
        {
            float t = 0f, lastClick = -9f;
            while (t < timeout)
            {
                Vector2 sc; string got;
                if (R123SlotSafe(uid, code, out sc, out got))
                {
                    R5MobileUI u = R5MobileUI.Instance;
                    if (u != null && u.dayIntro != null && u.dayIntro.Visible)
                    {
                        if (u.dayIntro.Elapsed > 0.35f && Time.unscaledTime - lastClick > 0.4f)
                        {
                            lastClick = Time.unscaledTime;
                            ClickPx("r123-slot-intro", new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                        }
                        yield return null;
                        t += Time.unscaledDeltaTime;
                        continue;
                    }
                    Vector2 screen = u.SafeToScreen(sc);
                    if (UiHitName(screen) == null || !UiHitName(screen).Contains("Status_")) { t += Time.unscaledDeltaTime; yield return null; continue; }
                    ClickPx("r123-slot-" + code + "-" + uid, screen);
                    yield return WaitReal(0.35f);
                    yield break;
                }
                R5MobileUI u2 = R5MobileUI.Instance;
                if (u2 != null && u2.dayIntro != null && u2.dayIntro.Visible && u2.dayIntro.Elapsed > 0.35f && Time.unscaledTime - lastClick > 0.4f)
                {
                    lastClick = Time.unscaledTime;
                    ClickPx("r123-slot-intro2", new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator R123TapUid(int uid)
        {
            r123TapWhy = "";
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (r3 == null || R5MobileUI.Instance == null) { r123TapWhy = "no runtime"; yield break; }
            ER3Building b;
            if (!r3.engine.by_uid.TryGetValue(uid, out b)) { r123TapWhy = "no building"; yield break; }
            BuildingInstance inst = r3.InstanceForUid(uid);
            if (inst == null) { r123TapWhy = "no instance"; yield break; }
            ui = R5MobileUI.Instance;
            ui.touch.InjectMode = true;
            if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.25f); }
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float waitUntil = Time.unscaledTime + 5f;
                while (Time.unscaledTime < waitUntil)
                {
                    Renderer rr = inst.GetComponentInChildren<Renderer>();
                    Vector3 wc = rr != null ? rr.bounds.center : R123FootprintWorldCenter(b.x, b.y, b.w, b.h);
                    Vector3 sp3 = cam.WorldToScreenPoint(wc);
                    Vector2 sp = new Vector2(sp3.x, sp3.y);
                    bool okRegion = sp3.z > 0f && sp.x > 0.15f * Screen.width && sp.x < 0.82f * Screen.width
                        && sp.y > 0.22f * Screen.height && sp.y < 0.78f * Screen.height;
                    bool overUi = ui.touch.IsOverUi(sp);
                    BuildingInstance pick = ui.bm != null ? ui.bm.PickBuildingAtScreen(sp) : null;
                    if (okRegion && !overUi && pick == inst) break;
                    Vector3 target = R123FootprintWorldCenter(b.x, b.y, b.w, b.h);
                    Vector2 center = R123ViewportCenterPx();
                    Vector2 fsp = new Vector2(cam.WorldToScreenPoint(target).x, cam.WorldToScreenPoint(target).y);
                    Vector2 delta = center - fsp;
                    if ((sp - center).magnitude > 0.2f * Mathf.Min(Screen.width, Screen.height) || !okRegion)
                    {
                        yield return R123PanToCell(b.x, b.y, b.w, b.h, null, 5f);
                        yield return WaitReal(0.15f);
                    }
                    else break;
                }
                Renderer rr2 = inst.GetComponentInChildren<Renderer>();
                Vector3 wc2 = rr2 != null ? rr2.bounds.center : R123FootprintWorldCenter(b.x, b.y, b.w, b.h);
                Vector3 s3 = cam.WorldToScreenPoint(wc2);
                Vector2 tap = new Vector2(s3.x, s3.y);
                if (s3.z <= 0f) break;
                BuildingInstance pick2 = ui.bm != null ? ui.bm.PickBuildingAtScreen(tap) : null;
                if (pick2 != inst)
                {
                    Vector3 sAlt = cam.WorldToScreenPoint(R123FootprintWorldCenter(b.x, b.y, b.w, b.h));
                    tap = new Vector2(sAlt.x, sAlt.y);
                }
                ui.touch.InjectDown(96, tap);
                yield return null; yield return null;
                ui.touch.InjectUp(96, tap);
                yield return WaitReal(0.45f);
                ui = R5MobileUI.Instance;
                if (ui != null && ui.detail.IsOpen && ui.detail.Uid == uid) { r123TapWhy = "tap"; yield break; }
                r123TapWhy = "tap miss " + attempt + " hit=" + (UiHitName(tap) ?? "null");
                yield return WaitReal(0.2f);
            }
            ui = R5MobileUI.Instance;
            if (ui != null && !ui.detail.IsOpen)
            {
                ui.OpenDetailFor(inst);
                yield return WaitReal(0.3f);
                r123TapWhy = "ui fallback";
            }
        }

        private Vector2 R123DetailActionClick()
        {
            R5MobileUI u = R5MobileUI.Instance;
            Vector2 c;
            if (u != null && u.detail != null && u.detail.TryGetActionCenterSafe(out c)) { ClickSafe("r123-detail-action", c); return c; }
            return new Vector2(-1f, -1f);
        }

        private IEnumerator RunR123ManualE2E()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            float allT0 = Time.realtimeSinceStartup;
            var report = new Dictionary<string, object>();
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui.touch.InjectMode = true;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            F9Check("r123 e2e tutorial done", !PrologueBridge.TutorialActive && e != null && e.manual, "manual=" + (e != null && e.manual));
            if (gm == null || r3 == null || e == null) { yield break; }
            e.EnsureComputed();
            ER3Building houseB = null, stallB = null, roadB = null;
            foreach (ER3Building b in e.buildings)
            {
                if (b.bid == "harbor_hut" && houseB == null) houseB = b;
                if (b.bid == "stall" && stallB == null) stallB = b;
                if (b.is_road && roadB == null) roadB = b;
            }
            F9Check("r123 e2e base buildings", houseB != null && stallB != null && roadB != null,
                "house=" + (houseB != null ? houseB.uid : -1) + " stall=" + (stallB != null ? stallB.uid : -1) + " road=" + (roadB != null ? roadB.uid : -1));

            // ---- E: pause / speed / day-crossing timers
            Vector2 pauseLocal, speedLocal;
            TopButtonLocal(0, out pauseLocal);
            TopButtonLocal(1, out speedLocal);
            float tBeforePause = e.t;
            ClickSafe("r123-pause", pauseLocal);
            yield return WaitReal(0.25f);
            bool paused = ui.PausedNow && Mathf.Approximately(Time.timeScale, 0f);
            yield return WaitReal(1.2f);
            float tAfterPause = e.t;
            F9Check("r123 e2e pause freezes engine t", paused && Mathf.Abs(tAfterPause - tBeforePause) < 0.001f, "paused=" + paused + " t=" + tBeforePause + "->" + tAfterPause);
            ui.HandleBack();
            yield return WaitReal(0.35f);
            F9Check("r123 e2e resume restores 1x", !ui.PausedNow && Mathf.Approximately(Time.timeScale, 1f));
            yield return R123SetSpeed(1);
            float ts1 = Time.timeScale; float eT1 = e.t; float real1 = Time.unscaledTime;
            yield return WaitReal(2.2f);
            float dGame1 = e.t - eT1; float dReal1 = Time.unscaledTime - real1;
            yield return R123SetSpeed(2);
            float ts2 = Time.timeScale; float eT2 = e.t; float real2 = Time.unscaledTime;
            yield return WaitReal(2.2f);
            float dGame2 = e.t - eT2; float dReal2 = Time.unscaledTime - real2;
            F9Check("r123 e2e speed 2x/3x tick rate", Mathf.Approximately(ts1, 2f) && Mathf.Approximately(ts2, 3f)
                && dGame1 >= 3.5f && dGame1 <= 5.5f && dGame2 >= 5f && dGame2 <= 7.5f,
                "2x t+" + dGame1 + "/" + dReal1.ToString("0.0") + "s 3x t+" + dGame2 + "/" + dReal2.ToString("0.0") + "s");
            report["issue_E_pause_speed"] = new Dictionary<string, object>
            {
                ["paused_engine_frozen"] = paused && Mathf.Abs(tAfterPause - tBeforePause) < 0.001f,
                ["speed2x_ticks"] = dGame1, ["speed2x_real_s"] = System.Math.Round((double)dReal1, 2),
                ["speed3x_ticks"] = dGame2, ["speed3x_real_s"] = System.Math.Round((double)dReal2, 2),
                ["run_in_background"] = Application.runInBackground,
            };
            // day crossing at 3x
            int dayBefore = gm.day;
            yield return R123WaitCond(() => GameManager.Instance != null && GameManager.Instance.day > dayBefore && GameManager.Instance.CurrentState == GameState.Normal
                && R5MobileUI.Instance != null && R5MobileUI.Instance.Active && !R5MobileUI.Instance.dayIntro.Visible, 55f);
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance; cam = Camera.main;
            yield return R123SetSpeed(0);
            ui.touch.InjectMode = true;
            F9Check("r123 e2e day crossing next day", gm.day >= dayBefore + 1 && e.day == gm.day && !PrologueBridge.TutorialActive,
                "gmDay=" + gm.day + " engDay=" + e.day + " t=" + e.t);
            report["issue_E_day_cross"] = new Dictionary<string, object>
            { ["day_before"] = dayBefore, ["day_after"] = gm.day, ["engine_day"] = e.day, ["real_s"] = System.Math.Round((double)(Time.realtimeSinceStartup - allT0), 1) };
            yield return WaitReal(0.3f);
            yield return ShotWin("r123_e2e_day2_start.png");

            // ---- invalid overlap placement exception
            BuildingData houseData = R5Data.DataFor("harbor_hut", false);
            yield return R123StartCard("harbor_hut");
            Vector2Int plazaCell = FountainZone.InteriorCells != null && FountainZone.InteriorCells.Length > 0
                ? FountainZone.InteriorCells[0] : new Vector2Int(e.map.fountainX, e.map.fountainY);
            Vector2Int fpH = R56Storefront.Footprint(houseData, 0);
            yield return R123PanToCell(plazaCell.x, plazaCell.y, fpH.x, fpH.y,
                () => ui.bm.HasPreview && ui.bm.PreviewCell == plazaCell, 6f);
            yield return null;
            int bBeforeOverlap = e.buildings.Count;
            bool overlapBlocked = ui.bm.HasPreview && !ui.bm.PreviewCanBuild && !ui.placement.ConfirmInteractable;
            R123ClickAction("confirm");
            yield return WaitReal(0.3f);
            bool overlapNoop = e.buildings.Count == bBeforeOverlap && gm.CurrentState == GameState.Building;
            F9Check("r123 e2e overlap/plaza rejected", overlapBlocked && overlapNoop,
                "blocked=" + overlapBlocked + " noop=" + overlapNoop + " reason=" + ui.bm.PreviewDenyReason + " toast=" + ui.LastToast);
            yield return R123CleanupPlacement();
            yield return WaitReal(0.25f);

            // ---- place second house through real UI
            double funds0 = e.funds;
            yield return R123StartCard("harbor_hut");
            F9Check("r123 e2e house2 card", ui.placement.CurrentMode == R5PlacementUi.Mode.Place, "mode=" + ui.placement.CurrentMode);
            int hx, hy;
            bool hfound = R123PickCellNearRoad(houseData, out hx, out hy);
            F9Check("r123 e2e house2 cell adjacent road", hfound, hx + "," + hy);
            if (!hfound) { yield return R123CleanupPlacement(); yield break; }
            Vector2Int fpH2 = ui.bm.PreviewFootprint;
            var houseTarget = new Vector2Int(hx, hy);
            yield return R123PanToCell(hx, hy, fpH2.x, fpH2.y, () => ui.bm.HasPreview && ui.bm.PreviewCell == houseTarget, 7f);
            yield return null;
            F9Check("r123 e2e house2 preview", ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable,
                "cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " reason=" + ui.bm.PreviewDenyReason);
            R123ClickAction("confirm");
            yield return WaitReal(0.5f);
            int house2Uid = -1;
            ER3Building house2 = null;
            foreach (ER3Building b in e.buildings) if (b.bid == "harbor_hut" && b.uid != houseB.uid) { house2 = b; house2Uid = b.uid; break; }
            double charge = funds0 - e.funds;
            F9Check("r123 e2e house2 placed constructing", house2 != null && house2.state == 0 && house2.build_stage == 0 && house2.build_stages >= 2,
                house2 != null ? "uid=" + house2.uid + " stages=" + house2.build_stages + " charge=" + charge.ToString("0.0") + " toast=" + ui.LastToast : "missing");
            if (house2 == null) yield break;

            // double click build icon: second click inside stage lock must not advance
            yield return R123WaitCond(() => house2.state == 0 && e.t >= house2.stage_until && house2.build_stage == 0, 5f);
            Vector2 slotBuild = Vector2.zero; string slotCode = "";
            yield return R123WaitSlotSafe(house2Uid, "build", 4f, (c, code) => { slotBuild = c; slotCode = code; });
            int stageAfterFirst = house2.build_stage;
            string toast2 = "";
            if (slotBuild != Vector2.zero)
            {
                ClickSafe("r123-build-first", slotBuild);
                ClickSafe("r123-build-second", slotBuild);
                yield return WaitReal(0.12f);
                toast2 = ui.LastToast;
            }
            else
            {
                yield return R123TapUid(house2Uid);
                if (ui.detail.IsOpen && ui.detail.Uid == house2Uid)
                {
                    R123DetailActionClick();
                    yield return null;
                    R123DetailActionClick();
                    yield return WaitReal(0.12f);
                    toast2 = ui.LastToast;
                    ui.detail.Close();
                }
            }
            F9Check("r123 e2e build lock blocks double click", stageAfterFirst == 0 && house2.build_stage == 1 && house2.state == 0,
                "stage=" + house2.build_stage + " toast=" + toast2 + " buildStages=" + house2.build_stages);
            report["anim"] = new Dictionary<string, object> { ["stage_anim_sec"] = e.ManualRules.stage_anim_sec, ["after_first"] = stageAfterFirst, ["after_second"] = house2.build_stage, ["toast"] = toast2 };
            yield return R123CleanupPlacement();

            // save/reload mid-construction stage 1
            yield return R123SaveReload("mid_construct");
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            ER3Building h2r;
            bool h2exists = e.by_uid.TryGetValue(house2Uid, out h2r);
            F9Check("r123 e2e reload mid-construction", r123ReloadOk && h2exists && h2r.state == 0 && h2r.build_stage == 1,
                "reload=" + r123ReloadOk + " exists=" + h2exists + " stage=" + (h2exists ? h2r.build_stage : -1) + " state=" + (h2exists ? h2r.state : -1));
            house2 = h2exists ? h2r : null;
            if (house2 == null) yield break;
            // finish remaining stages via actual status icon clicks
            while (house2.state == 0)
            {
                yield return R123WaitCond(() => e.t >= house2.stage_until && house2.state == 0, 5f);
                yield return R123ClickSlotWait(house2Uid, "build", 4f);
                yield return WaitReal(0.2f);
                if (e.t < house2.stage_until) yield return WaitReal(0.6f);
            }
            F9Check("r123 e2e house2 completed by icon clicks", house2.state == 1 && house2.build_stage == house2.build_stages,
                "state=" + house2.state + " stage=" + house2.build_stage + "/" + house2.build_stages + " t=" + e.t);
            double fundsAfterBuild = e.funds;

            // ---- C: residence cycle, pending blocks further accumulation, collect double click
            float waitStart = Time.unscaledTime;
            yield return R123WaitCond(() => house2.income_ready, 22f);
            bool ready1 = house2.income_ready;
            double pending1 = house2.pending_income;
            double nextAt1 = house2.next_income_at;
            F9Check("r123 e2e residence becomes ready", ready1 && pending1 > 0.01,
                "ready=" + ready1 + " pending=" + pending1.ToString("0.###") + " next=" + nextAt1 + " t=" + e.t + " wait=" + (Time.unscaledTime - waitStart).ToString("0.0"));
            float tReady = e.t;
            yield return R123WaitCond(() => e.t >= tReady + 3, 5f);
            F9Check("r123 e2e residence pending blocks new accrual (C)", house2.income_ready && Mathf.Abs((float)(house2.pending_income - pending1)) < 0.001f
                && Mathf.Abs((float)(house2.next_income_at - nextAt1)) < 0.001f,
                "pending=" + pending1.ToString("0.###") + "->" + house2.pending_income.ToString("0.###") + " next=" + nextAt1 + "->" + house2.next_income_at);
            report["issue_C_pending_block"] = new Dictionary<string, object>
            {
                ["pending_at_ready"] = pending1, ["pending_after_extra_ticks"] = house2.pending_income,
                ["next_income_at_before"] = nextAt1, ["next_income_at_after"] = house2.next_income_at,
                ["cycle_sec"] = e.ManualRules.residence_cycle_sec, ["accumulate"] = e.ManualRules.residence_accumulate,
            };
            // save/reload while pending ready
            yield return R123SaveReload("residence_pending");
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            bool hrOk = e.by_uid.TryGetValue(house2Uid, out house2);
            F9Check("r123 e2e reload residence pending", r123ReloadOk && hrOk && house2.state == 1 && house2.income_ready
                && Mathf.Abs((float)(house2.pending_income - pending1)) < 0.05f,
                "reload=" + r123ReloadOk + " ready=" + (hrOk && house2.income_ready) + " pending=" + (hrOk ? house2.pending_income : -1).ToString("0.###") + " want=" + pending1.ToString("0.###"));
            if (!hrOk) yield break;
            Vector2 hsc = Vector2.zero; string hcode = "";
            yield return R123WaitSlotSafe(house2Uid, "collect", 5f, (c, code) => { hsc = c; hcode = code; });
            if (hsc != Vector2.zero)
            {
                double fBefore = e.funds;
                double pendBefore = house2.pending_income;
                ClickSafe("r123-collect-house", hsc);
                ClickSafe("r123-collect-house-double", hsc);
                yield return WaitReal(0.4f);
                double gained = e.funds - fBefore;
                F9Check("r123 e2e residence collect once (double click safe)", house2.income_ready == false && house2.pending_income == 0
                    && Mathf.Abs((float)(gained - pendBefore)) < 0.01f,
                    "gained=" + gained.ToString("0.###") + " want=" + pendBefore.ToString("0.###") + " ready=" + house2.income_ready + " toast=" + ui.LastToast);
                report["residence_collect"] = new Dictionary<string, object> { ["gained"] = gained, ["double_click_extra"] = gained - pendBefore, ["toast"] = ui.LastToast };
            }
            else F9Check("r123 e2e residence collect icon", false, "no collect slot");

            // ---- shop: double-click restock, open, reload mid-open, pending waste A, reload pending, collect
            r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            ER3Building stallNow;
            if (!e.by_uid.TryGetValue(stallB.uid, out stallNow)) { F9Check("r123 e2e stall exists", false); yield break; }
            double stock0 = e.stock;
            // ensure phase0
            if (stallNow.shop_phase != 0) { yield return R123ClickSlotWait(stallB.uid, "collect", 5f); yield return WaitReal(0.3f); }
            Vector2 ssc = Vector2.zero; string scode = "";
            yield return R123WaitSlotSafe(stallB.uid, "restock", 5f, (c, code) => { ssc = c; scode = code; });
            double stock1 = e.stock;
            if (ssc != Vector2.zero)
            {
                ClickSafe("r123-restock-first", ssc);
                ClickSafe("r123-restock-double", ssc);
                yield return WaitReal(0.15f);
            }
            double nRestock = e.ManualRules.RestockFor("stall");
            F9Check("r123 e2e stall restock double click charges once", stallNow.shop_phase == 1 && Mathf.Abs((float)((stock1 - e.stock) - nRestock)) < 0.15f,
                "phase=" + stallNow.shop_phase + " stockDelta=" + (stock1 - e.stock).ToString("0.###") + " want=" + nRestock + " lot=" + stallNow.lot_goods + " toast=" + ui.LastToast);
            // spend a little time open then save/reload mid-open
            double openAt = stallNow.open_at;
            float openT0 = e.t;
            yield return R123WaitCond(() => e.t >= openT0 + 3 || stallNow.shop_phase != 1, 6f);
            double lotBeforeReload = stallNow.lot_goods;
            double pendBeforeReload = stallNow.pending_income;
            yield return R123SaveReload("shop_open");
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            bool stOpenOk = e.by_uid.TryGetValue(stallB.uid, out stallNow);
            F9Check("r123 e2e reload shop open phase", r123ReloadOk && stOpenOk && (stallNow.shop_phase == 1 || stallNow.shop_phase == 2)
                && Mathf.Abs((float)(stallNow.lot_goods - lotBeforeReload)) < 0.2f + 0f
                && Mathf.Abs((float)(stallNow.open_at - openAt)) < 0.01f,
                "reload=" + r123ReloadOk + " phase=" + (stOpenOk ? stallNow.shop_phase : -1) + " lot=" + (stOpenOk ? stallNow.lot_goods : -1) + "->" + lotBeforeReload
                + " pend=" + (stOpenOk ? stallNow.pending_income : -1) + "->" + pendBeforeReload + " openAt=" + (stOpenOk ? stallNow.open_at : -1) + "->" + openAt);
            if (!stOpenOk) yield break;
            // wait for phase2 (open timeout or lot empty)
            yield return R123WaitCond(() => stallNow.shop_phase == 2, 40f);
            bool phase2 = stallNow.shop_phase == 2;
            double soldApprox = stallNow.b.price > 0 ? stallNow.pending_income / stallNow.b.price : 0;
            double wasted = nRestock - soldApprox;
            F9Check("r123 e2e shop opens and times out", phase2 && stallNow.pending_income > 0.01,
                "phase=" + stallNow.shop_phase + " pend=" + stallNow.pending_income.ToString("0.###") + " t-open=" + (e.t - stallNow.open_at)
                + " sold=" + soldApprox.ToString("0.###") + " waste=" + wasted.ToString("0.###"));
            report["issue_A_shop_leftover"] = new Dictionary<string, object>
            {
                ["restock_lot"] = nRestock, ["sold_est"] = soldApprox, ["waste_est"] = wasted,
                ["open_seconds"] = e.t - stallNow.open_at, ["pending_income"] = stallNow.pending_income,
                ["pop_total"] = e.TotalPop(), ["price"] = stallNow.b.price,
            };
            // save/reload at phase2 pending, then double-click collect
            double pendPhase2 = stallNow.pending_income;
            yield return R123SaveReload("shop_pending");
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            bool spOk = e.by_uid.TryGetValue(stallB.uid, out stallNow);
            F9Check("r123 e2e reload shop pending", r123ReloadOk && spOk && stallNow.shop_phase == 2
                && Mathf.Abs((float)(stallNow.pending_income - pendPhase2)) < 0.05f,
                "reload=" + r123ReloadOk + " phase=" + (spOk ? stallNow.shop_phase : -1) + " pend=" + (spOk ? stallNow.pending_income : -1).ToString("0.###") + " want=" + pendPhase2.ToString("0.###"));
            if (!spOk) yield break;
            double fBeforeShop = e.funds;
            Vector2 shsc = Vector2.zero; string shcode = "";
            yield return R123WaitSlotSafe(stallB.uid, "collect", 5f, (c, code) => { shsc = c; shcode = code; });
            if (shsc != Vector2.zero)
            {
                ClickSafe("r123-shop-collect", shsc);
                ClickSafe("r123-shop-collect-double", shsc);
                yield return WaitReal(0.4f);
            }
            F9Check("r123 e2e shop collect once (double click safe)", stallNow.shop_phase == 0 && Mathf.Abs((float)(stallNow.pending_income)) < 0.001f
                && Mathf.Abs((float)(e.funds - fBeforeShop - pendPhase2)) < 0.05f,
                "phase=" + stallNow.shop_phase + " pend=" + stallNow.pending_income.ToString("0.###") + " gained=" + (e.funds - fBeforeShop).ToString("0.###")
                + " want=" + pendPhase2.ToString("0.###") + " toast=" + ui.LastToast);

            // ---- farm: place, plant carrot via detail crop cell, reload growing/ripe, harvest via detail action
            yield return R123StartCard("farm");
            BuildingData farmData = R5Data.DataFor("farm", false);
            int fx = -1, fy = -1;
            bool ffound = farmData != null && (R123PickCellNearRoad(farmData, out fx, out fy) || R123FindCell(farmData, 0, false, out fx, out fy));
            F9Check("r123 e2e farm cell", ffound && ui.placement.CurrentMode == R5PlacementUi.Mode.Place, fx + "," + fy);
            if (!ffound) { yield return R123CleanupPlacement(); yield break; }
            Vector2Int fpF = ui.bm.PreviewFootprint;
            var farmTarget = new Vector2Int(fx, fy);
            yield return R123PanToCell(fx, fy, fpF.x, fpF.y, () => ui.bm.HasPreview && ui.bm.PreviewCell == farmTarget, 7f);
            yield return null;
            bool farmValid = ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable;
            if (farmValid) R123ClickAction("confirm");
            yield return WaitReal(0.5f);
            ER3Building farmB = null;
            foreach (ER3Building b in e.buildings) if (b.bid == "farm" && b.uid != 0) farmB = b;
            bool farmPlaced = farmValid && farmB != null;
            if (farmPlaced && farmB.state != 1) yield return R123WaitCond(() => farmB.state == 1, 22f);
            F9Check("r123 e2e farm placed", farmPlaced && farmB.state == 1,
                farmValid ? ("uid=" + (farmB != null ? farmB.uid : -1) + " state=" + (farmB != null ? farmB.state : -1) + " toast=" + ui.LastToast) : "invalid reason=" + ui.bm.PreviewDenyReason);
            if (farmB == null) { yield return R123CleanupPlacement(); yield break; }
            yield return WaitReal(0.3f);
            yield return R123TapUid(farmB.uid);
            yield return WaitReal(0.2f);
            F9Check("r123 e2e farm detail open", ui.detail.IsOpen && ui.detail.Uid == farmB.uid, "why=" + r123TapWhy + " open=" + ui.detail.IsOpen + " uid=" + ui.detail.Uid);
            int carrotIdx = -1; Vector2 cropC = Vector2.zero;
            for (int i = 0; i < 4; i++)
            {
                Vector2 c2; string cid;
                if (ui.detail.TryGetCropCenterSafe(i, out c2, out cid) && cid == "carrot") { carrotIdx = i; cropC = c2; break; }
            }
            F9Check("r123 e2e farm carrot crop cell", carrotIdx >= 0);
            if (carrotIdx >= 0)
            {
                ClickSafe("r123-crop-carrot", cropC);
                yield return WaitReal(0.4f);
            }
            ER3Building farmNow;
            e.by_uid.TryGetValue(farmB.uid, out farmNow);
            F9Check("r123 e2e farm planted growing", farmNow != null && farmNow.crop == "carrot" && farmNow.crop_phase == 1 && farmNow.ripe_at > e.t,
                farmNow != null ? "crop=" + farmNow.crop + " phase=" + farmNow.crop_phase + " ripe=" + farmNow.ripe_at + " t=" + e.t : "missing");
            if (ui.detail.IsOpen) ui.detail.Close();
            yield return WaitReal(0.25f);
            if (farmNow == null) yield break;
            double ripeAt1 = farmNow.ripe_at;
            // save/reload while growing
            yield return R123SaveReload("farm_growing");
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            bool fgOk = e.by_uid.TryGetValue(farmB.uid, out farmNow);
            F9Check("r123 e2e reload farm growing", r123ReloadOk && fgOk && farmNow.crop == "carrot" && farmNow.crop_phase == 1
                && Mathf.Abs((float)(farmNow.ripe_at - ripeAt1)) < 0.01f,
                "reload=" + r123ReloadOk + " crop=" + (fgOk ? farmNow.crop : "?") + " phase=" + (fgOk ? farmNow.crop_phase : -1) + " ripe=" + (fgOk ? farmNow.ripe_at : -1) + "->" + ripeAt1);
            if (!fgOk) yield break;
            yield return R123WaitCond(() => farmNow.crop_phase == 2, 25f);
            F9Check("r123 e2e farm ripens manually", farmNow.crop_phase == 2, "phase=" + farmNow.crop_phase + " t=" + e.t + " ripe=" + farmNow.ripe_at);
            yield return R123SaveReload("farm_ripe");
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            bool frOk = e.by_uid.TryGetValue(farmB.uid, out farmNow);
            F9Check("r123 e2e reload farm ripe", r123ReloadOk && frOk && farmNow.crop_phase == 2,
                "reload=" + r123ReloadOk + " phase=" + (frOk ? farmNow.crop_phase : -1));
            if (!frOk) yield break;
            yield return R123TapUid(farmB.uid);
            double stockBeforeHarvest = e.stock;
            double yieldAmt = farmNow.b.yield;
            bool acted = false;
            if (ui.detail.IsOpen && ui.detail.Uid == farmB.uid)
            {
                string acode = ui.detail.ActionCode;
                bool aus = ui.detail.ActionUsable;
                if (acode == "harvest" && aus) { R123DetailActionClick(); acted = true; }
                yield return WaitReal(0.4f);
                double stockDeltaH = e.stock + e.ManualRules.stage_anim_sec * 0.1 - stockBeforeHarvest;
                F9Check("r123 e2e farm harvest via detail action", acted && farmNow.crop_phase == 0
                    && e.stock - stockBeforeHarvest >= yieldAmt - 0.3f,
                    "acted=" + acted + " code=" + acode + " usable=" + aus + " phase=" + farmNow.crop_phase + " stock+" + (e.stock - stockBeforeHarvest).ToString("0.###") + " want=" + yieldAmt);
                ui.detail.Close();
            }
            else F9Check("r123 e2e farm detail reopen", false, "why=" + r123TapWhy);
            yield return WaitReal(0.25f);

            // ---- road disconnect through real UI, pending still collectable, timer paused, zero-income shop collect B, reconnect
            r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            ER3Building roadNow = null;
            foreach (ER3Building b in e.buildings) if (b.is_road) { roadNow = b; break; }
            int roadUid = roadNow != null ? roadNow.uid : roadB.uid;
            int rx = roadNow != null ? roadNow.x : 0, ry = roadNow != null ? roadNow.y : 0, rw = roadNow != null ? roadNow.w : 2, rh = roadNow != null ? roadNow.h : 2;
            // make house ready before disconnect
            ER3Building hNow;
            if (e.by_uid.TryGetValue(house2Uid, out hNow))
            {
                yield return R123WaitCond(() => hNow.income_ready, 22f);
            }
            yield return R123TapUid(roadUid);
            bool roadDetail = ui.detail.IsOpen && ui.detail.Uid == roadUid;
            Vector2 demC;
            bool gotDem = BoundsCenter("detail.demolish", out demC);
            if (roadDetail && gotDem)
            {
                ClickSafe("r123-road-demolish", demC);
                yield return WaitReal(0.4f);
                if (ui.placement.ModalOpen && ui.placement.TryGetModalCenterSafe(true, out Vector2 okC))
                {
                    ClickSafe("r123-road-demolish-ok", okC);
                    yield return WaitReal(0.5f);
                }
            }
            bool roadGone = !e.by_uid.ContainsKey(roadUid) && !e.buildings.Exists(b => b.is_road);
            if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.25f); }
            e.EnsureComputed();
            bool disconnected = roadGone && e.by_uid.TryGetValue(house2Uid, out hNow) && !hNow.accessible;
            F9Check("r123 e2e road demolish disconnects buildings", disconnected,
                "roadDetail=" + roadDetail + " why=" + r123TapWhy + " roadGone=" + roadGone + " acc=" + (e.by_uid.ContainsKey(house2Uid) ? hNow.accessible.ToString() : "missing"));
            // pending residence still collectable while disconnected
            double pendDis = hNow != null ? hNow.pending_income : 0;
            bool readyDis = hNow != null && hNow.income_ready;
            if (readyDis)
            {
                double f0 = e.funds;
                yield return R123ClickSlotWait(house2Uid, "collect", 14f);
                yield return WaitReal(0.4f);
                F9Check("r123 e2e disconnected pending collectable", !hNow.income_ready && Mathf.Abs((float)(e.funds - f0 - pendDis)) < 0.01f,
                    "readyBefore=" + readyDis + " got=" + (e.funds - f0).ToString("0.###") + " want=" + pendDis.ToString("0.###") + " toast=" + ui.LastToast);
            }
            else F9Check("r123 e2e disconnected pending collectable", false, "ready=" + readyDis + " pending=" + pendDis);
            // timer paused while disconnected
            double nextDis = hNow != null ? hNow.next_income_at : 0;
            float td0 = e.t;
            yield return R123WaitCond(() => e.t >= td0 + 16, 24f);
            bool pausedTimer = hNow != null && !hNow.income_ready && Mathf.Abs((float)hNow.pending_income) < 0.001f && hNow.next_income_at > nextDis + 10f;
            F9Check("r123 e2e disconnected residence timer paused", pausedTimer,
                "ready=" + (hNow != null && hNow.income_ready) + " pending=" + (hNow != null ? hNow.pending_income : -1) + " next=" + nextDis + "->" + (hNow != null ? hNow.next_income_at : -1) + " t=" + e.t);
            // save/reload disconnected
            yield return R123SaveReload("disconnected");
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            e.EnsureComputed();
            bool disReload = r123ReloadOk && !e.buildings.Exists(b => b.is_road) && e.by_uid.TryGetValue(house2Uid, out hNow) && !hNow.accessible;
            F9Check("r123 e2e reload disconnected", disReload, "reload=" + r123ReloadOk + " roads=" + e.buildings.FindAll(b => b.is_road).Count + " acc=" + (e.by_uid.ContainsKey(house2Uid) ? hNow.accessible.ToString() : "missing"));

            // issue B: shop restock while disconnected -> 30s timeout -> zero-income collect
            ER3Building stDis = null;
            e.by_uid.TryGetValue(stallB.uid, out stDis);
            if (stDis != null && stDis.shop_phase == 2) { yield return R123ClickSlotWait(stallB.uid, "collect", 5f); yield return WaitReal(0.3f); }
            if (stDis != null && stDis.shop_phase == 1) { yield return R123WaitCond(() => stDis.shop_phase == 2, 35f); yield return R123ClickSlotWait(stallB.uid, "collect", 5f); yield return WaitReal(0.3f); }
            if (stDis != null && stDis.shop_phase == 0)
            {
                Vector2 rsc; string rcode;
                yield return R123ClickSlotWait(stallB.uid, "restock", 4f);
                F9Check("r123 e2e disconnected shop restock allowed", stDis.shop_phase == 1, "phase=" + stDis.shop_phase + " toast=" + ui.LastToast);
                double openAtD = stDis.open_at;
                yield return R123SetSpeed(1);
                yield return R123WaitCond(() => stDis.shop_phase == 2, 25f);
                yield return R123SetSpeed(0);
                bool zeroPhase = stDis.shop_phase == 2 && Mathf.Abs((float)stDis.pending_income) < 0.001f;
                double fundsBeforeZero = e.funds;
                Vector2 zsc = Vector2.zero; string zcode = "";
                yield return R123WaitSlotSafe(stallB.uid, "collect", 4f, (c, code) => { zsc = c; zcode = code; });
                bool zSlot = zsc != Vector2.zero;
                if (zSlot)
                {
                    ClickSafe("r123-zero-collect", zsc);
                    yield return WaitReal(0.4f);
                }
                F9Check("r123 e2e zero-income shop collect (B)", zeroPhase && zSlot && stDis.shop_phase == 0 && Mathf.Abs((float)(e.funds - fundsBeforeZero)) < 0.01f,
                    "phase=" + stDis.shop_phase + " slot=" + zSlot + " pending=" + stDis.pending_income + " fundsDelta=" + (e.funds - fundsBeforeZero).ToString("0.###") + " toast=" + ui.LastToast);
                report["issue_B_zero_collect"] = new Dictionary<string, object>
                {
                    ["phase2_reached"] = zeroPhase, ["pending_at_phase2"] = 0.0, ["collect_allowed"] = zSlot && stDis.shop_phase == 0,
                    ["funds_delta"] = e.funds - fundsBeforeZero, ["toast"] = ui.LastToast, ["open_seconds"] = e.t - openAtD,
                };
            }
            else F9Check("r123 e2e disconnected shop restock state", false, "stall=" + (stDis != null ? stDis.shop_phase : -1));

            // reconnect road via real road card at former cell (touch plaza)
            if (ui.detail != null && ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
            yield return R123CleanupPlacement();
            yield return R123WaitCond(() => GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Normal
                && R5MobileUI.Instance != null && R5MobileUI.Instance.Active && !R5MobileUI.Instance.dayIntro.Visible, 10f);
            r3 = EconomyR3Runtime.Instance; e = r3.engine; ui = R5MobileUI.Instance;
            BuildingData roadData = R5Data.DataFor("road", false);
            bool oldCellOk = roadData != null && r3.CanPlaceBuilding(roadData, rx, ry);
            if (!oldCellOk)
            {
                for (int y = 44; y <= 68 && !oldCellOk; y++)
                    for (int x = 20; x <= 42; x++)
                    {
                        if (x + roadData.width > e.w || y + roadData.height > e.h) continue;
                        if (!F9RectTouchesPlaza(x, y, roadData.width, roadData.height)) continue;
                        if (!r3.CanPlaceBuilding(roadData, x, y)) continue;
                        rx = x; ry = y; oldCellOk = true; break;
                    }
            }
            F9Check("r123 e2e reconnect road cell", oldCellOk, rx + "," + ry);
            if (oldCellOk)
            {
                yield return R123StartCard("road");
                var rStart = new Vector2Int(rx, ry);
                yield return R123PanToCell(rx, ry, roadData.width, roadData.height,
                    () => ui.placement.RoadStartCell == rStart && ui.placement.RoadPhase == R123RoadPhase.Start, 6f);
                yield return null;
                R123ClickAction("confirm");
                yield return F9Wait(() => ui.placement.RoadPhase == R123RoadPhase.End, 3f);
                R123ClickAction("confirm");
                yield return F9Wait(() => e.buildings.Exists(b => b.is_road), 4f);
                yield return WaitReal(0.4f);
                e.EnsureComputed();
                bool conn = e.buildings.Exists(b => b.is_road && b.accessible);
                e.by_uid.TryGetValue(house2Uid, out hNow);
                F9Check("r123 e2e road reconnect restores access", conn && hNow != null && hNow.accessible,
                    "conn=" + conn + " houseAcc=" + (hNow != null ? hNow.accessible : false) + " toast=" + ui.LastToast);
                if (hNow != null)
                {
                    yield return R123WaitCond(() => hNow.income_ready, 22f);
                    F9Check("r123 e2e residence timer resumes after reconnect", hNow.income_ready && hNow.pending_income > 0,
                        "ready=" + hNow.income_ready + " pending=" + hNow.pending_income.ToString("0.###") + " t=" + e.t);
                }
            }

            report["elapsed_s"] = System.Math.Round((double)(Time.realtimeSinceStartup - allT0), 1);
            try { File.WriteAllText(Path.Combine(outDir, "manual_e2e_report.json"), ER3Json.Write(report, true), System.Text.Encoding.UTF8); } catch { }
            F9Check("r123 e2e elapsed bounded", Time.realtimeSinceStartup - allT0 < 300f, "elapsed=" + (Time.realtimeSinceStartup - allT0).ToString("0.0"));
            Debug.Log("[R123E2E] done elapsed=" + (Time.realtimeSinceStartup - allT0).ToString("0.0"));
        }

        private IEnumerator RunR123Road()
        {
            yield return WaitActive();
            yield return StageTown();
            yield return WaitActive();
            yield return BeginRt(rtW, rtH);
            yield return WaitFrames(4);
            if (ui.dayIntro.Visible) ui.dayIntro.HideImmediate();
            yield return WaitReal(0.35f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            ui.touch.InjectMode = true;
            CameraController cc = ui.CameraCtrl;
            BuildingData road = R5Data.DataFor("road", false);
            Check("r123 road data", road != null);
            if (road == null) { yield return EndRt(); yield break; }
            double unit = R5Data.UnitCost(road);
            int rw = Mathf.Max(1, road.width), rh = Mathf.Max(1, road.height);
            Vector2Int start, end; List<Vector2Int> path;
            bool planOk = R123FindRoadPlan(road, out start, out end, out path);
            Check("r123 road plan " + start.x + "," + start.y + " -> " + end.x + "," + end.y + " n=" + path.Count, planOk && path.Count >= 3);
            if (!planOk || path.Count < 3) { yield return EndRt(); yield break; }

            // select road card -> Start phase
            yield return R123StartCard("road");
            Check("r123 road mode", ui.placement.CurrentMode == R5PlacementUi.Mode.Road && gm.CurrentState == GameState.Building);
            Check("r123 road phase start", ui.placement.RoadPhase == R123RoadPhase.Start && !ui.placement.RoadHasStart);
            Check("r123 road rotate hidden", !ui.placement.RotateVisible);
            Check("r123 road bar visible", ui.placement.RoadBarVisible);
            yield return null; yield return null;
            Check("r123 road start preview centered", ui.bm.HasPreview && ui.bm.PreviewCell == R123CenterCell());
            int roads0 = CountRoads();
            double funds0 = R5Data.Funds();

            // Start X exits road mode
            Check("r123 road start cancel visible", ui.placement.CancelVisible && ui.placement.ConfirmVisible);
            R123ClickAction("cancel");
            yield return WaitReal(0.45f);
            Check("r123 road start X exits", gm.CurrentState == GameState.Normal && ui.placement.CurrentMode == R5PlacementUi.Mode.None);
            Check("r123 road start X no road/charge", CountRoads() == roads0 && Mathf.Abs((float)(R5Data.Funds() - funds0)) <= (float)FundsTol(0.8f));

            // re-enter and pan to start
            if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.25f); }
            yield return R123StartCard("road");
            yield return R123PanToCell(start.x, start.y, rw, rh,
                () => ui.placement.CurrentMode == R5PlacementUi.Mode.Road && ui.placement.RoadStartCell == start);
            yield return null;
            Check("r123 road start centered cell=" + ui.placement.RoadStartCell.x + "," + ui.placement.RoadStartCell.y,
                ui.placement.RoadStartCell == start && ui.placement.RoadPhase == R123RoadPhase.Start);
            Check("r123 road start single valid", ui.placement.RoadPathCount == 1 && ui.placement.ConfirmInteractable && ui.placement.ConfirmVisible);

            // Start confirm locks without charge/placement
            double fundsBeforeLock = R5Data.Funds();
            int roadsBeforeLock = CountRoads();
            R123ClickAction("confirm");
            yield return WaitReal(0.35f);
            Check("r123 road start locked phase", ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadHasStart);
            Check("r123 road lock keeps start", ui.placement.RoadStartCell == start);
            Check("r123 road lock no road/charge", CountRoads() == roadsBeforeLock && Mathf.Abs((float)(R5Data.Funds() - fundsBeforeLock)) <= (float)FundsTol(0.6f));
            Check("r123 road lock stays building", gm.CurrentState == GameState.Building && ui.placement.CurrentMode == R5PlacementUi.Mode.Road);

            // pan to end -> live L path
            yield return R123PanToCell(end.x, end.y, rw, rh,
                () => ui.placement.RoadEndCell == end && ui.placement.RoadPathCount == path.Count);
            yield return null;
            Check("r123 road end cell=" + ui.placement.RoadEndCell.x + "," + ui.placement.RoadEndCell.y + " n=" + ui.placement.RoadPathCount + " want=" + path.Count,
                ui.placement.RoadEndCell == end && ui.placement.RoadPathCount == path.Count);
            Check("r123 road price", Mathf.Abs((float)(ui.placement.RoadPrice - path.Count * unit)) < 0.01f);
            bool shapeOk = ui.placement.RoadPathCells.Count == path.Count;
            for (int i = 0; shapeOk && i < path.Count; i++) if (ui.placement.RoadPathCells[i] != path[i]) shapeOk = false;
            Check("r123 road L shape", shapeOk);
            Check("r123 road end confirm enabled", ui.placement.ConfirmInteractable && ui.placement.ConfirmVisible);

            // End X -> back to Start, preserves start, no charge
            double fundsBeforeBack = R5Data.Funds();
            int roadsBeforeBack = CountRoads();
            R123ClickAction("cancel");
            yield return WaitReal(0.35f);
            Check("r123 road end X back to start phase", ui.placement.RoadPhase == R123RoadPhase.Start && !ui.placement.RoadHasStart && gm.CurrentState == GameState.Building);
            Check("r123 road end X keeps start cell=" + ui.placement.RoadStartCell.x + "," + ui.placement.RoadStartCell.y, ui.placement.RoadStartCell == start);
            Check("r123 road end X no road/charge", CountRoads() == roadsBeforeBack && Mathf.Abs((float)(R5Data.Funds() - fundsBeforeBack)) <= (float)FundsTol(0.6f));

            // lock again, move to end, Esc = End X -> Start
            R123ClickAction("confirm");
            yield return WaitReal(0.3f);
            Check("r123 road relock", ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadStartCell == start);
            yield return R123PanToCell(end.x, end.y, rw, rh,
                () => ui.placement.RoadEndCell == end && ui.placement.RoadPathCount == path.Count);
            yield return null;
            bool escOk = ui.HandleBack();
            yield return WaitReal(0.3f);
            Check("r123 road esc returns start", escOk && ui.placement.RoadPhase == R123RoadPhase.Start && ui.placement.RoadStartCell == start && gm.CurrentState == GameState.Building);

            // lock again -> illegal end (plaza) disabled
            R123ClickAction("confirm");
            yield return WaitReal(0.3f);
            Vector2Int bad = new Vector2Int(e.map.fountainX, e.map.fountainY);
            if (FountainZone.InteriorCells != null && FountainZone.InteriorCells.Length > 0) bad = FountainZone.InteriorCells[0];
            yield return R123PanToCell(bad.x, bad.y, rw, rh,
                () => ui.placement.RoadEndCell == bad, 6f);
            yield return null;
            int roadsBad = CountRoads();
            double fundsBad = R5Data.Funds();
            Check("r123 road illegal end disabled cell=" + ui.placement.RoadEndCell.x + "," + ui.placement.RoadEndCell.y + " reason=" + ui.placement.RoadReasonText + " count=" + ui.placement.RoadPathCount,
                ui.placement.RoadEndCell == bad && (!ui.placement.ConfirmInteractable || ui.placement.RoadPathCount == 0));
            if (!ui.placement.ConfirmInteractable)
            {
                R123ClickAction("confirm");
                yield return WaitReal(0.3f);
            }
            Check("r123 road illegal no road/charge", CountRoads() == roadsBad && Mathf.Abs((float)(R5Data.Funds() - fundsBad)) <= (float)FundsTol(0.6f) && gm.CurrentState == GameState.Building);

            // pan back to legal end -> confirm builds whole path + exits
            yield return R123PanToCell(end.x, end.y, rw, rh,
                () => ui.placement.RoadEndCell == end && ui.placement.RoadPathCount == path.Count && ui.placement.RoadAllCellsValid);
            yield return null;
            Check("r123 road legal end restored", ui.placement.RoadEndCell == end && ui.placement.ConfirmInteractable && ui.placement.RoadPathCount == path.Count);
            int roadsBefore = CountRoads();
            double fundsBefore = R5Data.Funds();
            float tBuild = Time.unscaledTime;
            bool clicked = R123ClickAction("confirm");
            yield return WaitReal(0.55f);
            int added = CountRoads() - roadsBefore;
            double spent = fundsBefore - R5Data.Funds();
            Check("r123 road confirm placed " + added + " want=" + path.Count + " clicked=" + clicked + " toast=" + ui.LastToast, added == path.Count);
            Check("r123 road charged once", Mathf.Abs((float)(spent - path.Count * unit)) <= (float)FundsTol(Time.unscaledTime - tBuild) + 0.08f);
            Check("r123 road confirm exits", gm.CurrentState == GameState.Normal && ui.placement.CurrentMode == R5PlacementUi.Mode.None && !ui.bm.InBuildMode);
            Check("r123 road confirm no auto catalog", !ui.catalog.IsOpen);
            Check("r123 road reset start", ui.placement.RoadPhase == R123RoadPhase.Start && !ui.placement.RoadHasStart && ui.placement.RoadPathCount == 0);
            Check("r123 road overlay cleared", ui.overlay == null || !ui.overlay.HasStatic);
            Check("r123 road pointers released", ui.touch.PointerCount == 0);

            yield return EndRt();
            ui.touch.InjectMode = false;
        }
    }
}
