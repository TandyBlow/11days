# -*- coding: utf-8 -*-
import io
ROOT = 'D:/others/TapTapGameJam/11days_U6_R11/'

# 1) R114VisualFit: release fitted sprite on destroy
p = ROOT + 'Assets/Scripts/R114/R114VisualFit.cs'
s = io.open(p, encoding='utf-8').read()
anchor = '    private void RestoreRaw(BuildingData data, int orient)'
assert anchor in s
add = '''    private void OnDestroy()
    {
        if (appliedNonIdentity && fittedSprite != null && fittedSprite != rawSprite)
        {
            if (Application.isPlaying) Destroy(fittedSprite);
            else DestroyImmediate(fittedSprite);
        }
        fittedSprite = null;
    }

'''
if 'private void OnDestroy()' not in s:
    s = s.replace(anchor, add + anchor)
    io.open(p, 'w', encoding='utf-8', newline='\n').write(s)
    print('visualfit ok')

# 2) R116.cs: perf scenario
p2 = ROOT + 'Assets/Scripts/MobileUIR5/R5ScenarioRunner.R116.cs'
t = io.open(p2, encoding='utf-8').read()
anchor = '        // -r5scenario r116_build -r116mode showcase|dense'
assert anchor in t
perf = '''        private Dictionary<string, object> R116TexSummary()
        {
            int count = 0; double mb = 0;
            foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (t == null) continue;
                count++;
                double bpp = R61Bpp(t.format);
                double mip = t.mipmapCount > 1 ? 4.0 / 3.0 : 1.0;
                mb += t.width * (double)t.height * bpp * mip / 1048576.0;
            }
            int spCount = 0, fitted = 0;
            foreach (Sprite sp in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (sp == null) continue;
                spCount++;
                if ((sp.name ?? "").EndsWith("_r114", StringComparison.Ordinal)) fitted++;
            }
            return new Dictionary<string, object>
            {
                ["textures"] = count, ["texture_mb"] = Math.Round(mb, 2), ["sprites"] = spCount, ["fitted_sprites"] = fitted,
                ["allocated_mb"] = Math.Round(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576.0, 2),
                ["reserved_mb"] = Math.Round(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576.0, 2),
                ["mono_mb"] = Math.Round(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576.0, 2),
            };
        }

        // -r5scenario r116_perf：目录加载、动态 Sprite 释放、密集城镇帧时间、放置/拆除卡顿、存档增长
        private IEnumerator RunR116Perf()
        {
            Application.runInBackground = true;
            float tStart = Time.realtimeSinceStartup;
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.4f);
            yield return PrepareDay(9);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            BuildManager bm = BuildManager.Instance;
            GridSystem grid = bm != null ? bm.GetGrid() : null;
            GameManager gm = GameManager.Instance;
            if (e == null || grid == null || gm == null) { Check("r116 perf runtime", false); yield break; }
            R6SetFunds(e, 500000);
            r3.SyncHud();
            Time.timeScale = 0f;
            var rep = new Dictionary<string, object>();
            rep["schema"] = "r116-perf-1";
            rep["first_frame_s"] = Math.Round(tStart, 2);
            rep["baseline"] = R116TexSummary();

            // 1) 目录打开：逐项实例化 + 视觉对齐
            var sw = new System.Diagnostics.Stopwatch();
            var loadMs = new List<double>();
            int loaded = 0;
            foreach (R114Catalog.Item it in R114Catalog.All())
            {
                if (it.isTrue) continue;
                BuildingData d = R114Catalog.DataFor(it);
                if (d == null || d.prefab == null) continue;
                sw.Restart();
                GameObject g = Instantiate(d.prefab, grid.GetWorldPosition(0, 0), Quaternion.identity, bm.buildingParent);
                R114VisualFit f = R114VisualFit.Ensure(g, d);
                f.ApplyNow();
                sw.Stop();
                loadMs.Add(sw.Elapsed.TotalMilliseconds);
                loaded++;
                Destroy(g);
            }
            yield return null;
            yield return null;
            double loadSum = 0, loadMax = 0;
            foreach (double x in loadMs) { loadSum += x; if (x > loadMax) loadMax = x; }
            rep["catalog_load"] = new Dictionary<string, object>
            {
                ["items"] = loaded, ["total_ms"] = Math.Round(loadSum, 2),
                ["avg_ms"] = loaded > 0 ? Math.Round(loadSum / loaded, 3) : 0, ["max_ms"] = Math.Round(loadMax, 3),
                ["state"] = R116TexSummary(),
            };

            // 2) 动态 Sprite 释放：创建 → 销毁后计数应回落
            int fittedBefore = (int)R116TexSummary()["fitted_sprites"];
            BuildingData hd = R114Catalog.BaseData("harbor_hut");
            int fittedMid = fittedBefore, fittedAfter = fittedBefore;
            if (hd != null && hd.prefab != null)
            {
                GameObject hg = Instantiate(hd.prefab, grid.GetWorldPosition(0, 0), Quaternion.identity, bm.buildingParent);
                R114VisualFit hf = R114VisualFit.Ensure(hg, hd);
                hf.ApplyNow();
                fittedMid = (int)R116TexSummary()["fitted_sprites"];
                Destroy(hg);
                yield return null;
                yield return null;
                fittedAfter = (int)R116TexSummary()["fitted_sprites"];
            }
            rep["fixed_sprite_release"] = new Dictionary<string, object>
            {
                ["before"] = fittedBefore, ["after_create"] = fittedMid, ["after_destroy"] = fittedAfter,
                ["released"] = fittedAfter <= fittedBefore,
            };
            Check("r116 perf fitted sprite released", fittedMid == fittedBefore + 1 && fittedAfter == fittedBefore,
                "before=" + fittedBefore + " mid=" + fittedMid + " after=" + fittedAfter);

            // 3) 密集城镇渲染帧时间 + 放置/拆除卡顿
            int ox = -1, oy = -1;
            Check("r116 perf dense land", R114FindLandRect(e, 40, 28, out ox, out oy), "origin=" + ox + "," + oy);
            if (ox >= 0)
            {
                Action<string, string, bool, int, int, int> put = (id, skin, isTrue, x, y, rot) =>
                {
                    R114PlaceAny(e, id, skin, isTrue, ox + x, oy + y, rot);
                };
                Action<int, int, int> road = (x, y, rot) =>
                {
                    R114PlaceAny(e, "road", null, false, ox + x, oy + y, rot);
                };
                R116BuildDense(put, road);
                liveEnsure(e, r3);
                yield return null;
                yield return null;
                foreach (R61Decoration dec in FindObjectsOfType<R61Decoration>(true))
                    if (dec != null) dec.ApplyState((dec.GetComponent<R56Storefront>() != null ? dec.GetComponent<R56Storefront>().State : 0) & 1);
                yield return null;
                R61SetLighting(0.30f);
                R114HideAllCanvases();
                R114FrameBuildings(grid, new List<Vector2Int> { new Vector2Int(ox, oy), new Vector2Int(ox + 39, oy + 27) }, 2.0f);
                yield return null; yield return null;
                for (int i = 0; i < 12; i++) yield return null;
                var dt = new List<double>();
                for (int i = 0; i < 120; i++)
                {
                    sw.Restart();
                    yield return null;
                    sw.Stop();
                    dt.Add(sw.Elapsed.TotalMilliseconds);
                }
                long d0, d1, d2, d3;
                var dense = R61Stats(dt, out d0, out d1, out d2, out d3);
                dense["draw_calls_note"] = "player frame timing";
                rep["dense_render"] = dense;
                rep["dense_town"] = new Dictionary<string, object> { ["buildings"] = e.buildings.Count, ["origin"] = new[] { ox, oy } };

                int px = -1, py = -1;
                for (int y = oy; y < oy + 27 && px < 0; y++)
                    for (int x = ox; x < ox + 39; x++)
                    {
                        int i0 = y * e.w + x;
                        if (e.cells[i0] != ER3Map.LAND || e.occ[i0] >= 0) continue;
                        if (e.cells[i0 + 1] != ER3Map.LAND || e.occ[i0 + 1] >= 0) continue;
                        if (e.cells[i0 + e.w] != ER3Map.LAND || e.occ[i0 + e.w] >= 0) continue;
                        if (e.cells[i0 + e.w + 1] != ER3Map.LAND || e.occ[i0 + e.w + 1] >= 0) continue;
                        px = x; py = y; break;
                    }
                double placeMs = -1, placeFrameMs = -1, demolishMs = -1, demolishFrameMs = -1;
                if (px >= 0)
                {
                    sw.Restart();
                    GameObject pg = R114PlaceAny(e, "well", null, false, px, py, 0);
                    sw.Stop();
                    placeMs = sw.Elapsed.TotalMilliseconds;
                    sw.Restart(); yield return null; sw.Stop();
                    placeFrameMs = sw.Elapsed.TotalMilliseconds;
                    ER3Building wb = null;
                    foreach (ER3Building b in e.buildings) if (b != null && b.bid == "well" && b.x == px && b.y == py) { wb = b; break; }
                    if (wb != null)
                    {
                        sw.Restart();
                        e.Demolish(wb.uid, true);
                        sw.Stop();
                        demolishMs = sw.Elapsed.TotalMilliseconds;
                        sw.Restart(); yield return null; sw.Stop();
                        demolishFrameMs = sw.Elapsed.TotalMilliseconds;
                    }
                    if (pg != null) Destroy(pg);
                    yield return null;
                }
                rep["build_demolish"] = new Dictionary<string, object>
                {
                    ["cell"] = new[] { px, py }, ["place_ms"] = Math.Round(placeMs, 2), ["place_frame_ms"] = Math.Round(placeFrameMs, 2),
                    ["demolish_ms"] = Math.Round(demolishMs, 2), ["demolish_frame_ms"] = Math.Round(demolishFrameMs, 2),
                };
                Check("r116 perf place/demolish", px >= 0 && placeMs >= 0 && demolishMs >= 0, "place=" + placeMs + " demolish=" + demolishMs);
            }

            // 4) 存档增长
            string savePath = SaveManager.GetSaveFilePath();
            long sizeBefore = File.Exists(savePath) ? new FileInfo(savePath).Length : 0;
            sw.Restart();
            gm.SaveGameState();
            yield return null;
            sw.Stop();
            long sizeAfter = File.Exists(savePath) ? new FileInfo(savePath).Length : 0;
            rep["save_reload"] = new Dictionary<string, object>
            {
                ["save_before_bytes"] = sizeBefore, ["save_after_bytes"] = sizeAfter,
                ["save_ms"] = Math.Round(sw.Elapsed.TotalMilliseconds, 2), ["day"] = gm.day, ["buildings"] = e.buildings.Count,
            };
            rep["final"] = R116TexSummary();
            R6Write("r116_perf_report.json", rep);
            Check("r116 perf report", File.Exists(Path.Combine(outDir, "r116_perf_report.json")), "written");
        }

'''
if 'RunR116Perf()' not in t:
    t = t.replace(anchor, perf + anchor)
    io.open(p2, 'w', encoding='utf-8', newline='\n').write(t)
    print('perf ok')

# 3) dispatch
p3 = ROOT + 'Assets/Scripts/MobileUIR5/R5ScenarioRunner.cs'
u = io.open(p3, encoding='utf-8').read()
old = '                case "r116_build": body = RunR116Build(); break;'
new = '                case "r116_build": body = RunR116Build(); break;\n                case "r116_perf": body = RunR116Perf(); break;'
assert old in u
u = u.replace(old, new)
io.open(p3, 'w', encoding='utf-8', newline='\n').write(u)
print('dispatch ok')
