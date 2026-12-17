using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R61 visual evidence: base / decor / trees layouts and mixed all-32 town day/dusk/night captures.
    public partial class R5ScenarioRunner
    {
        private GameObject R61SpawnVisual(ER3Building b)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildManager bm = BuildManager.Instance;
            if (r3 == null || bm == null || b == null) return null;
            BuildingData data = r3.DataFor(b.bid, b.is_true);
            if (data == null || data.prefab == null) return null;
            GridSystem grid = bm.GetGrid();
            Vector3 pos = grid != null ? grid.GetWorldPosition(b.x, b.y) : Vector3.zero;
            GameObject go = Instantiate(data.prefab, pos, Quaternion.identity, bm.buildingParent);
            BuildingInstance inst = go.GetComponent<BuildingInstance>();
            if (inst == null) { Destroy(go); return null; }
            r3.BindPlaced(inst, data, b.uid);
            if (b.d != null && b.d.swap_footprint)
            {
                R56Storefront st = inst.GetComponent<R56Storefront>();
                if (st != null) st.SetState(b.rot);
            }
            if (grid != null)
            {
                FountainZone.RegisterOnGrid(grid, data, b.x, b.y, b.w, b.h, inst);
                grid.PlaceObjectOnArea(b.x, b.y, b.w, b.h, new PlacedObject(data, b.x, b.y, inst));
            }
            if (b.is_road) inst.RefreshRoadSprite();
            return go;
        }

        private int R61PlaceLive(ER3Engine e, string bid, int x, int y, int rot = 0)
        {
            ER3Building b = e.Place(bid, x, y, active: true, rot: rot, quiet: true);
            if (b == null) return -1;
            e.EnsureComputed();
            R61SpawnVisual(b);
            return b.uid;
        }

        private ER3Engine R61RunSim(string strategy)
        {
            var sim = new R7Sim { e = new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: 1, init_fountain: true), strategy = strategy };
            R7SetupItems(sim);
            R7BuildRoadCandidates(sim);
            sim.e.EnsureComputed();
            List<Vector2Int> cells = R7CellOrder(sim.e, sim.mode);
            int totalTicks = 9 * (int)sim.e.rules.day_seconds;
            for (int k = 0; k < totalTicks; k++)
            {
                if (sim.e.day <= 9) R7BotStep(sim, cells);
                sim.e.Tick();
            }
            sim.e.EnsureComputed();
            return sim.e;
        }

        private void R61SetLighting(float progress)
        {
            DayLighting.ProgressOverride = progress;
            DayCycleVisual.ProgressOverride = progress;
        }

        private IEnumerator R61CaptureRaw(string fileName, int w = 1920, int h = 1080)
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) yield break;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = RenderTexture.active;
            float oldAspect = cam.aspect;
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            yield return new WaitForEndOfFrame();
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false, false);
            File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
            cam.targetTexture = null;
            cam.aspect = oldAspect;
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(tex);
            yield return null;
        }

        private bool R61FindFreeCellNear(ER3Engine e, string bid, int rot, int fx, int fy, out int ox, out int oy)
        {
            var def = e.Def(bid);
            ox = oy = -1;
            if (def == null) return false;
            ER3Engine.Footprint(def, rot, out int fw, out int fh);
            var cands = new List<Vector2Int>();
            for (int y = 4; y < e.h - fh; y++)
                for (int x = 4; x < e.w - fw; x++) cands.Add(new Vector2Int(x, y));
            cands.Sort((a, b) =>
            {
                int da = Mathf.Abs(a.x - fx) + Mathf.Abs(a.y - fy);
                int db = Mathf.Abs(b.x - fx) + Mathf.Abs(b.y - fy);
                if (da != db) return da.CompareTo(db);
                if (a.y != b.y) return a.y.CompareTo(b.y);
                return a.x.CompareTo(b.x);
            });
            foreach (var c in cands)
            {
                if (!e.CanPlace(bid, c.x, c.y, -1, rot)) continue;
                ox = c.x; oy = c.y;
                return true;
            }
            return false;
        }

        private IEnumerator RunR61Visual()
        {
            string layout = EconomyR3Mode.ArgValue("-r61layout") ?? "decor";
            yield return WaitActive(30f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r61 visual runtime", false); yield break; }
            if (cam == null) cam = Camera.main;
            Check("r61 visual formal", EconomyR3Mode.Enabled && WatercolorBuildingMap.Formal, "enabled=" + EconomyR3Mode.Enabled);
            yield return PrepareDay(9);
            r3 = EconomyR3Runtime.Instance;
            ER3Engine live = r3.engine;
            R6SetFunds(live, 400000);
            r3.SyncHud();
            // clear the initial fountain binding is not needed; live already contains fountain
            string simStrategy = layout == "base" ? "natural_management" : "decoration_beautify";
            ER3Engine sim = R61RunSim(simStrategy);
            int copied = 0, copyFail = 0;
            foreach (ER3Building b in sim.buildings)
            {
                if (b.bid == "fountain") continue;
                int uid = R61PlaceLive(live, b.bid, b.x, b.y, b.rot);
                if (uid > 0) copied++; else copyFail++;
            }
            live.EnsureComputed();
            Check("r61 visual copied sim layout", copied > 0 && copyFail == 0, "sim=" + sim.buildings.Count + " copied=" + copied + " fail=" + copyFail + " layout=" + layout);

            // Ensure all 32 decoration tags exist on the decor/trees layout; add explicit connected fence/wall clusters.
            var decTags = new HashSet<string>();
            if (layout != "base")
            {
                foreach (ER3Building b in live.buildings)
                    if (b.bid != null && b.bid.StartsWith("r61_", StringComparison.Ordinal)) decTags.Add(b.bid);
                int missing = 0;
                foreach (var d in R61DecorationEconomy.Entries.Values)
                {
                    if (decTags.Contains(d.id)) continue;
                    int mx, my;
                    if (R61FindFreeCellNear(live, d.id, 0, 31, 56, out mx, out my) && R61PlaceLive(live, d.id, mx, my, 0) > 0)
                    {
                        decTags.Add(d.id); copied++;
                    }
                    else missing++;
                }
                Check("r61 visual all 32 styles", decTags.Count == 32, "styles=" + decTags.Count + " missing=" + missing);
                int fenceN = 0, wallN = 0;
                // connected horizontal fence with corner + gap, and L-shaped stone wall nearby
                int fy = -1, fx = -1;
                for (int y = 36; y < 76 && fy < 0; y++)
                    for (int x = 12; x < 50 && fy < 0; x++)
                    {
                        bool ok = true;
                        for (int k = 0; k < 5; k++) if (!live.CanPlace("r61_fence_white", x + k, y)) { ok = false; break; }
                        if (ok && live.CanPlace("r61_fence_white", x + 2, y + 1)) { fx = x; fy = y; }
                    }
                if (fx >= 0)
                {
                    for (int k = 0; k < 5; k++)
                        if (R61PlaceLive(live, "r61_fence_white", fx + k, fy) > 0) fenceN++;
                    if (R61PlaceLive(live, "r61_fence_white", fx + 2, fy + 1) > 0) fenceN++;
                }
                Check("r61 visual fence cluster", fenceN >= 5, "placed=" + fenceN + " at=" + fx + "," + fy);
                int wx = -1, wy = -1;
                for (int y = 32; y < 78 && wy < 0; y++)
                    for (int x = 12; x < 50 && wy < 0; x++)
                    {
                        bool ok = true;
                        for (int k = 0; k < 4; k++) if (!live.CanPlace("r61_stone_wall", x + k, y)) { ok = false; break; }
                        if (ok && live.CanPlace("r61_stone_wall", x + 3, y + 1) && live.CanPlace("r61_stone_wall", x + 3, y + 2)) { wx = x; wy = y; }
                    }
                if (wx >= 0)
                {
                    for (int k = 0; k < 4; k++)
                        if (R61PlaceLive(live, "r61_stone_wall", wx + k, wy) > 0) wallN++;
                    if (R61PlaceLive(live, "r61_stone_wall", wx + 3, wy + 1) > 0) wallN++;
                    if (R61PlaceLive(live, "r61_stone_wall", wx + 3, wy + 2) > 0) wallN++;
                }
                Check("r61 visual wall cluster", wallN >= 5, "placed=" + wallN + " at=" + wx + "," + wy);
            }
            if (layout == "trees")
            {
                int treeN = 0;
                for (int i = 0; i < 18; i++)
                {
                    int tx, ty;
                    if (R61FindFreeCellNear(live, "big_tree", 0, 31 + (i % 5 - 2) * 5, 56 + (i / 5 - 1) * 6, out tx, out ty)
                        && R61PlaceLive(live, "big_tree", tx, ty) > 0) treeN++;
                }
                Check("r61 visual trees added", treeN >= 8, "trees=" + treeN);
            }
            live.EnsureComputed();
            r3.SyncHud();
            r3.SyncAllVisuals();
            r3.RefreshRoadSprites();
            if (R5MobileUI.Instance != null) R5MobileUI.Instance.DevSkipDayIntro();
            yield return null; yield return null;

            // fixed camera covering the same grid rectangle for all three layouts
            GridSystem grid = BuildManager.Instance.GetGrid();
            Vector3[] corners =
            {
                grid.GetWorldPosition(8, 18), grid.GetWorldPosition(56, 18),
                grid.GetWorldPosition(56, 84), grid.GetWorldPosition(8, 84),
            };
            float xmin = 1e9f, xmax = -1e9f, ymin = 1e9f, ymax = -1e9f;
            foreach (Vector3 p in corners)
            {
                if (p.x < xmin) xmin = p.x; if (p.x > xmax) xmax = p.x;
                if (p.y < ymin) ymin = p.y; if (p.y > ymax) ymax = p.y;
            }
            float aspect = 1920f / 1080f;
            float cx = (xmin + xmax) * 0.5f, cy = (ymin + ymax) * 0.5f;
            float ortho = Mathf.Max((xmax - xmin) * 0.5f / aspect, (ymax - ymin) * 0.5f) * 1.04f;
            cam.orthographic = true;
            cam.transform.position = new Vector3(cx, cy, -10f);
            cam.orthographicSize = ortho;
            R41SunLight sunLight = FindObjectOfType<R41SunLight>();
            yield return WaitReal(0.5f);

            float[] progresses = { 0.30f, 0.68f, 0.95f };
            string[] labels = { "day", "dusk", "night" };
            var shots = new List<string>();
            for (int i = 0; i < progresses.Length; i++)
            {
                R61SetLighting(progresses[i]);
                yield return null; yield return null; yield return null;
                yield return WaitReal(0.35f);
                string fn = "r61_visual_" + layout + "_" + labels[i] + ".png";
                yield return R61CaptureRaw(fn, 1920, 1080);
                shots.Add(fn);
                string sfn = "r61_visual_" + layout + "_" + labels[i] + "_screen.png";
                yield return ShotWin(sfn);
                shots.Add(sfn);
                Check("r61 visual shot " + layout + " " + labels[i], File.Exists(Path.Combine(outDir, fn)), fn);
                Check("r61 visual screen " + layout + " " + labels[i], File.Exists(Path.Combine(outDir, sfn)), sfn);
            }
            R61SetLighting(-1f);

            int roads = 0, res = 0, shops = 0, decorTotal = 0, baseTotal = 0;
            var tags = new HashSet<string>();
            var rows = new List<object>();
            foreach (ER3Building b in live.buildings)
            {
                if (b.is_road) roads++; else baseTotal++;
                if (b.bid != null && b.bid.StartsWith("r61_", StringComparison.Ordinal)) { decorTotal++; tags.Add(b.bid); }
                if (b.d != null && b.d.cat == "residence") res++;
                if (b.d != null && b.d.cat == "commerce") shops++;
                rows.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                    ["rot"] = b.rot, ["state"] = b.state, ["road"] = b.is_road, ["accessible"] = b.accessible,
                });
            }
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r61-visual-1", ["layout"] = layout, ["formal"] = EconomyR3Mode.Enabled,
                ["all32"] = tags.Count == 32, ["styles"] = tags.Count, ["decorTotal"] = decorTotal,
                ["buildings"] = live.buildings.Count, ["nonRoad"] = baseTotal, ["roads"] = roads,
                ["residences"] = res, ["commerce"] = shops, ["population"] = live.TotalPop(),
                ["camera"] = new Dictionary<string, object> { ["x"] = cx, ["y"] = cy, ["ortho"] = ortho, ["width"] = 1920, ["height"] = 1080 },
                ["lightingProgress"] = new Dictionary<string, object> { ["day"] = progresses[0], ["dusk"] = progresses[1], ["night"] = progresses[2] },
                ["shots"] = shots, ["stamp"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["rows"] = rows,
            };
            R6Write("r61_visual_" + layout + "_report.json", rep);
            R6Write("r61_visual_" + layout + "_layout.json", new Dictionary<string, object>
            {
                ["schema"] = "r61-visual-layout-1", ["layout"] = layout, ["buildings"] = rows,
            });
            Check("r61 visual report " + layout, File.Exists(Path.Combine(outDir, "r61_visual_" + layout + "_report.json")));
        }
    }
}
