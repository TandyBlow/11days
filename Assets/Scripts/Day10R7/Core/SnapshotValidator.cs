using System;
using System.Collections.Generic;

namespace Day10
{
    /// <summary>Checks a snapshot against the official footprint / plaza / land / road rules.</summary>
    public static class SnapshotValidator
    {
        public static List<string> Validate(Snapshot snap, Day10Config cfg = null)
        {
            var errs = new List<string>();
            if (snap == null) { errs.Add("snapshot is null"); return errs; }
            cfg = cfg ?? Day10Config.Default();
            int W = snap.width, H = snap.height;
            var owner = new int[W * H];
            for (int i = 0; i < owner.Length; i++) owner[i] = -1;
            var fountain = new bool[W * H];
            for (int y = snap.fy; y < snap.fy + snap.fh; y++)
                for (int x = snap.fx; x < snap.fx + snap.fw; x++)
                {
                    if (x < 0 || y < 0 || x >= W || y >= H) { errs.Add("fountain_out_of_bounds:" + x + "," + y); continue; }
                    fountain[y * W + x] = true;
                }
            double cx = snap.fx + snap.fw * 0.5, cy = snap.fy + snap.fh * 0.5;
            for (int bi = 0; bi < snap.buildings.Count; bi++)
            {
                var b = snap.buildings[bi];
                if (b.w <= 0 || b.h <= 0) { errs.Add("bad_footprint:" + b.id); continue; }
                for (int y = b.y; y < b.y + b.h; y++)
                    for (int x = b.x; x < b.x + b.w; x++)
                    {
                        if (x < 0 || y < 0 || x >= W || y >= H) { errs.Add("out_of_bounds:" + b.id + "@" + x + "," + y); continue; }
                        int f = y * W + x;
                        if (fountain[f]) errs.Add("overlaps_fountain:" + b.id + "@" + x + "," + y);
                        if (owner[f] >= 0 && owner[f] != bi) errs.Add("overlap:" + b.id + "_vs_" + snap.buildings[owner[f]].id + "@" + x + "," + y);
                        owner[f] = bi;
                        if (b.kind == BuildingKind.Road)
                        {
                            if (snap.TerrainAt(x, y) != 0) errs.Add("road_not_on_land:" + b.id + "@" + x + "," + y);
                        }
                        else
                        {
                            if (snap.TerrainAt(x, y) != 0) errs.Add("building_not_on_land:" + b.id + "@" + x + "," + y);
                            double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
                            if (dx * dx + dy * dy <= 9.4 * 9.4) errs.Add("building_in_plaza:" + b.id + "@" + x + "," + y);
                        }
                    }
            }
            var L = LayoutInfo.Build(snap, cfg);
            foreach (var w in L.warnings) errs.Add("layout_warning:" + w);
            foreach (var h in L.houses)
            {
                if (h.blockedReason != null) errs.Add("house_blocked:" + h.b.id + ":" + h.blockedReason);
                if (h.entranceCell != null && !L.RoadOrTemp(L.Flat(h.entranceCell[0], h.entranceCell[1])))
                    errs.Add("entrance_not_road:" + h.b.id);
            }
            foreach (var s in snap.buildings)
            {
                if (s.kind != BuildingKind.Shop) continue;
                bool adj = false;
                for (int y = s.y - 1; y <= s.y + s.h && !adj; y++)
                {
                    if (L.In(s.x - 1, y)) { int f = L.Flat(s.x - 1, y); if (L.RoadOrTemp(f) && L.inRoot[f]) adj = true; }
                    if (L.In(s.x + s.w, y)) { int f = L.Flat(s.x + s.w, y); if (L.RoadOrTemp(f) && L.inRoot[f]) adj = true; }
                }
                for (int x = s.x; x < s.x + s.w && !adj; x++)
                {
                    if (L.In(x, s.y - 1)) { int f = L.Flat(x, s.y - 1); if (L.RoadOrTemp(f) && L.inRoot[f]) adj = true; }
                    if (L.In(x, s.y + s.h)) { int f = L.Flat(x, s.y + s.h); if (L.RoadOrTemp(f) && L.inRoot[f]) adj = true; }
                }
                if (!adj) errs.Add("shop_not_on_reachable_road:" + s.id);
            }
            return errs;
        }
    }
}
