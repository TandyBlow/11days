using System.Collections;
using System.Collections.Generic;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R12.3 real-player placement / two-phase road driver.
    public partial class R5ScenarioRunner
    {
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
