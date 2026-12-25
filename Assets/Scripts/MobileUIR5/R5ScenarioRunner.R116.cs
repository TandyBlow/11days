using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R11.6 场景 A–L 与展示/高密度城镇：真实引擎放置 + 新美术引用。
    public partial class R5ScenarioRunner
    {
        private void R116PutRoad(Action<int, int, int> road, int x, int y)
        {
            road(x, y, 0);
        }

        private void R116PutFishery(ER3Engine e, int ox, int oy, Action<string, string, bool, int, int, int> put, int x, int y)
        {
            int gx, gy;
            if (R61FindFreeCellNear(e, "fishery", 0, ox + x, oy + y, out gx, out gy)) put("fishery", null, false, gx - ox, gy - oy, 0);
            else put("fishery", null, false, -1, -1, 0);
        }

        private void R116LayoutA(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 23; x += 2) R116PutRoad(road, x, 0);
            for (int col = 0; col < 3; col++) put("row_house", null, false, col * 8, 2, 0);
            for (int col = 0; col < 4; col++) put("stone_house", null, false, col * 4, 7, 0);
        }

        private void R116LayoutB(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 25; x += 2) R116PutRoad(road, x, 0);
            put("harbor_hut", null, false, 0, 2, 0);
            put("garden_cabin", null, false, 4, 2, 0);
            put("stone_house", null, false, 10, 2, 0);
            put("row_house", null, false, 14, 2, 0);
            put("apartment", null, false, 22, 2, 0);
            put("garden_cabin", "r59_color_terrace", false, 0, 8, 0);
            put("garden_cabin", "r59_flower_vine_cabin", false, 6, 8, 0);
            put("stone_house", "r59_white_stone_cottage", false, 12, 8, 0);
            put("garden_cabin", "r59_hydrangea_house", false, 16, 8, 0);
            put("stone_house", "r59_white_stone_cottage", false, 22, 8, 1);
        }

        private void R116LayoutC(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 27; x += 2) R116PutRoad(road, x, 8);
            put("cafe", null, false, 0, 10, 0);
            put("cafe", "r60_wine_bar", false, 6, 10, 0);
            put("fish_shop", null, false, 12, 10, 0);
            put("pottery_shop", null, false, 16, 10, 0);
            put("coastal_restaurant", null, false, 22, 10, 0);
            put("bakery", "r60_ice_cream", false, 0, 2, 1);
            put("bakery", "r60_dessert_house", false, 6, 2, 1);
            put("flower_shop", null, false, 12, 2, 0);
            put("pottery_shop", "r60_instrument_shop", false, 16, 2, 0);
            put("coastal_restaurant", "r60_seafood_restaurant", false, 22, 2, 0);
            put("stall", "r60_flower_cart", false, 24, 0, 0);
            put("stall", "r60_vegetable_stall", false, 26, 0, 0);
        }

        private void R116LayoutD(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 25; x += 2) R116PutRoad(road, x, 6);
            put("stone_house", null, false, 0, 8, 0);
            put("row_house", null, false, 4, 8, 0);
            put("apartment", null, false, 12, 8, 0);
            put("stone_house", "r59_white_stone_cottage", false, 18, 8, 0);
            put("pottery_shop", "r60_clock_shop", false, 22, 8, 0);
            put("cafe", null, false, 0, 0, 1);
            put("cafe", "r60_wine_bar", false, 6, 0, 1);
            put("fish_shop", null, false, 12, 0, 1);
            put("pottery_shop", null, false, 18, 0, 1);
            put("flower_shop", null, false, 24, 0, 0);
        }

        private void R116LayoutE(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 25; x += 2) R116PutRoad(road, x, 6);
            for (int y = 0; y <= 14; y += 2) { if (y == 6) continue; R116PutRoad(road, 12, y); }
            put("harbor_hut", null, false, 0, 0, 0);
            put("flower_shop", null, false, 4, 0, 0);
            put("clock_tower", null, false, 8, 0, 0);
            put("stall", "r60_vegetable_stall", false, 0, 4, 0);
            put("lamp", null, false, 2, 4, 0);
            put("bench", null, false, 4, 4, 0);
            put("stone_house", "r59_white_stone_cottage", false, 14, 0, 0);
            put("garden_cabin", "r59_color_terrace", false, 18, 0, 0);
            put("flowerbed", null, false, 24, 0, 0);
            put("stall", "r60_flower_cart", false, 6, 4, 0);
            put("lamp", null, false, 24, 4, 0);
            put("clinic", null, false, 0, 8, 0);
            put("pottery_shop", null, false, 6, 8, 0);
            put("bench", null, false, 6, 12, 0);
            put("flowerbed", null, false, 9, 12, 0);
            put("market", null, false, 14, 8, 0);
            put("cafe", "r60_wine_bar", false, 22, 8, 0);
            put("lamp", null, false, 22, 14, 0);
        }

        private void R116LayoutF(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 27; x += 2) { if (x == 12) continue; R116PutRoad(road, x, 10); }
            for (int y = 0; y <= 20; y += 2) R116PutRoad(road, 12, y);
            put("row_house", null, false, 0, 2, 0);
            put("stall", "r60_flower_cart", false, 8, 4, 0);
            put("cafe", null, false, 16, 2, 0);
            put("bakery", "r60_dessert_house", false, 22, 2, 0);
            put("stone_house", null, false, 2, 12, 0);
            put("stone_house", "r59_white_stone_cottage", false, 6, 12, 0);
            put("garden_cabin", "r59_color_terrace", false, 16, 12, 0);
            put("apartment", null, false, 22, 12, 0);
            put("pottery_shop", "r60_clock_shop", false, 16, 18, 0);
            put("well", null, false, 22, 18, 0);
            put("lamp", null, false, 24, 18, 0);
        }

        private void R116LayoutG(Action<string, string, bool, int, int, int> put, Action<int, int, int> road, ER3Engine e, int ox, int oy)
        {
            for (int x = 0; x <= 23; x += 2) R116PutRoad(road, x, 0);
            put("orchard", null, false, 0, 2, 0);
            put("ranch", null, false, 6, 2, 0);
            R116PutFishery(e, ox, oy, put, 14, 2);
            put("farm", null, false, 20, 2, 0);
            put("farm", null, false, 24, 2, 0);
            put("well", null, false, 14, 6, 0);
            put("farm", null, false, 16, 6, 0);
            put("farm", null, false, 20, 6, 0);
            put("farm", null, false, 0, 8, 0);
            put("farm", null, false, 4, 8, 0);
            put("stall", "r60_flower_cart", false, 8, 8, 0);
            put("stall", "r60_vegetable_stall", false, 10, 8, 0);
            put("big_tree", null, false, 12, 8, 0);
            put("lamp", null, false, 14, 8, 0);
            put("farm", null, false, 16, 10, 0);
            put("farm", null, false, 20, 10, 0);
        }

        private void R116LayoutH(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 27; x += 2) R116PutRoad(road, x, 8);
            put("clinic", null, false, 0, 10, 0);
            put("well", null, false, 6, 10, 0);
            put("clock_tower", null, false, 8, 12, 0);
            put("market", null, false, 16, 10, 0);
            put("apartment", null, false, 24, 10, 0);
            put("clock_tower", null, false, 0, 2, 0);
            put("well", null, false, 4, 2, 0);
            put("clinic", null, false, 6, 2, 0);
            put("apartment", null, false, 12, 2, 0);
            put("bench", null, false, 18, 2, 0);
            put("lamp", null, false, 20, 2, 0);
            put("flowerbed", null, false, 21, 2, 0);
            put("big_tree", null, false, 24, 2, 0);
        }

        private void R116LayoutI(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 23; x += 2) R116PutRoad(road, x, 0);
            put("harbor_hut", null, false, 0, 2, 0);
            put("garden_cabin", null, false, 4, 2, 0);
            put("garden_cabin", "r59_flower_vine_cabin", false, 10, 2, 0);
            put("cafe", null, false, 16, 2, 0);
            put("flower_shop", null, false, 22, 2, 0);
            put("bench", null, false, 26, 2, 0);
            put("lamp", null, false, 28, 2, 0);
            put("big_tree", null, false, 0, 8, 0);
            put("big_tree", null, false, 2, 8, 0);
            put("lamp", null, false, 4, 8, 0);
            put("bench", null, false, 5, 8, 0);
            put("bench", null, false, 8, 8, 1);
            put("flowerbed", null, false, 10, 8, 0);
            for (int k = 0; k < 5; k++) put("r61_fence_white", null, false, 12 + k, 8, 0);
            for (int k = 0; k < 4; k++) put("r61_stone_wall", null, false, 12 + k, 9, 0);
            put("r61_rose_arch", null, false, 18, 8, 0);
            put("r61_koi_pool", null, false, 20, 8, 0);
            put("r61_cafe_table", null, false, 24, 8, 0);
            put("r61_street_lamp", null, false, 26, 8, 0);
            put("r61_hydrangea_bush", null, false, 27, 8, 0);
            put("r61_wisteria_trellis", null, false, 0, 11, 0);
            put("r61_wooden_swing", null, false, 4, 11, 0);
            put("r61_kids_slide", null, false, 6, 11, 0);
            put("r61_seesaw", null, false, 10, 11, 0);
            put("r61_bike_rack", null, false, 12, 11, 0);
            put("r61_clothesline", null, false, 14, 11, 0);
            put("r61_birdbath", null, false, 16, 11, 0);
            put("r61_octagon_gazebo", null, false, 18, 11, 0);
            put("r61_waterlily_pond", null, false, 22, 11, 0);
            put("r61_stone_well", null, false, 26, 11, 0);
            put("r61_garden_rocker", null, false, 28, 11, 0);
        }

        private void R116LayoutJ(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 27; x += 2) R116PutRoad(road, x, 8);
            put("row_house", null, false, 0, 2, 0);
            put("apartment", null, true, 8, 2, 1);
            put("pottery_shop", null, true, 14, 2, 0);
            put("coastal_restaurant", null, true, 20, 2, 0);
            put("harbor_hut", null, true, 0, 10, 0);
            put("garden_cabin", "r59_flower_vine_cabin", true, 4, 10, 0);
            put("stone_house", null, true, 10, 10, 0);
            put("bakery", "r60_ice_cream", true, 14, 10, 0);
            put("stone_house", "r59_white_stone_cottage", true, 20, 10, 0);
            put("fish_shop", null, true, 24, 10, 0);
        }

        private void R116LayoutK(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 27; x += 2) R116PutRoad(road, x, 8);
            put("harbor_hut", null, false, 0, 10, 0);
            put("stilt_house", null, false, 4, 10, 0);
            put("bakery", null, false, 8, 10, 0);
            put("grocery", null, false, 14, 10, 0);
            put("cafe", null, false, 18, 10, 0);
            put("well", null, false, 24, 10, 0);
            put("lamp", null, false, 26, 10, 0);
            put("courtyard_house", null, false, 0, 0, 0);
            put("villa", null, false, 8, 0, 0);
            put("stone_house", null, false, 16, 0, 0);
            put("stone_house", "r59_white_stone_cottage", false, 20, 0, 0);
            put("garden_cabin", "r59_color_terrace", false, 24, 0, 0);
        }

        private void R116BuildDense(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 38; x += 2) { if (x == 18) continue; R116PutRoad(road, x, 6); R116PutRoad(road, x, 16); }
            for (int y = 0; y <= 26; y += 2) { if (y == 6 || y == 16) continue; R116PutRoad(road, 18, y); }
            R116PutRoad(road, 18, 6);
            R116PutRoad(road, 18, 16);
            put("row_house", null, false, 0, 0, 0);
            put("stone_house", null, false, 8, 0, 0);
            put("stone_house", null, false, 12, 0, 0);
            put("well", null, false, 16, 0, 0);
            put("stall", "r60_flower_cart", false, 16, 2, 0);
            put("stall", "r60_vegetable_stall", false, 16, 4, 0);
            put("garden_cabin", "r59_color_terrace", false, 20, 0, 0);
            put("garden_cabin", "r59_flower_vine_cabin", false, 26, 0, 0);
            put("stone_house", "r59_white_stone_cottage", false, 32, 0, 0);
            put("fish_shop", null, false, 36, 0, 0);
            put("cafe", null, false, 0, 8, 0);
            put("bakery", "r60_ice_cream", false, 6, 8, 0);
            put("cafe", "r60_wine_bar", false, 12, 8, 0);
            put("coastal_restaurant", null, false, 20, 8, 0);
            put("coastal_restaurant", "r60_seafood_restaurant", false, 28, 8, 0);
            put("pottery_shop", "r60_clock_shop", false, 36, 8, 1);
            put("row_house", null, false, 0, 18, 0);
            put("bakery", "r60_dessert_house", false, 8, 18, 0);
            put("well", null, false, 14, 18, 0);
            put("lamp", null, false, 16, 18, 0);
            put("bench", null, false, 16, 20, 0);
            put("orchard", null, false, 20, 18, 0);
            put("ranch", null, false, 26, 18, 0);
            put("clinic", null, false, 34, 18, 0);
            put("row_house", null, false, 0, 24, 0);
            put("clock_tower", null, false, 8, 24, 0);
            put("stall", "r60_flower_cart", false, 12, 24, 0);
            put("stall", "r60_vegetable_stall", false, 14, 24, 0);
            put("bench", null, false, 16, 24, 0);
            put("big_tree", null, false, 20, 24, 0);
            put("big_tree", null, false, 22, 24, 0);
            put("lamp", null, false, 24, 24, 0);
            put("flowerbed", null, false, 26, 24, 0);
            put("r61_cafe_table", null, false, 28, 24, 0);
            put("r61_wooden_swing", null, false, 30, 24, 0);
            put("r61_koi_pool", null, false, 32, 24, 0);
            put("r61_fence_white", null, false, 36, 24, 0);
            put("r61_stone_wall", null, false, 37, 24, 0);
            put("r61_rose_arch", null, false, 38, 24, 0);
        }

        private void R116BuildShowcase(Action<string, string, bool, int, int, int> put, Action<int, int, int> road, ER3Engine e, int ox, int oy)
        {
            for (int x = 0; x <= 38; x += 2) { if (x == 20) continue; R116PutRoad(road, x, 8); }
            for (int y = 0; y <= 26; y += 2) R116PutRoad(road, 20, y);
            // 南排（路南，朝北）
            put("coastal_restaurant", null, false, 0, 0, 0);
            put("cafe", null, false, 8, 0, 1);
            put("bakery", "r60_ice_cream", false, 14, 0, 1);
            put("coastal_restaurant", "r60_seafood_restaurant", false, 22, 0, 0);
            put("bakery", "r60_dessert_house", false, 30, 0, 1);
            put("stone_house", null, false, 36, 0, 0);
            put("stall", "r60_flower_cart", false, 0, 6, 0);
            put("stall", "r60_vegetable_stall", false, 2, 6, 0);
            put("bench", null, false, 4, 6, 0);
            put("lamp", null, false, 6, 6, 0);
            put("big_tree", null, false, 8, 6, 0);
            put("flowerbed", null, false, 10, 6, 0);
            put("lamp", null, false, 12, 6, 0);
            put("bench", null, false, 14, 6, 0);
            put("big_tree", null, false, 24, 6, 0);
            put("lamp", null, false, 26, 6, 0);
            // 北排（路北）：生产区 + 住宅
            put("orchard", null, false, 0, 10, 0);
            put("ranch", null, false, 6, 10, 0);
            R116PutFishery(e, ox, oy, put, 14, 10);
            put("well", null, false, 16, 14, 0);
            put("lamp", null, false, 18, 14, 0);
            put("garden_cabin", "r59_color_terrace", false, 22, 10, 0);
            put("stone_house", "r59_white_stone_cottage", false, 28, 10, 0);
            put("garden_cabin", "r59_flower_vine_cabin", false, 32, 10, 0);
            put("lamp", null, false, 38, 10, 0);
            // 第三排（路南）：公共设施 + 商业
            put("market", null, false, 0, 16, 0);
            put("cafe", "r60_wine_bar", false, 8, 16, 0);
            put("apartment", null, false, 14, 16, 0);
            put("clinic", null, false, 22, 16, 0);
            put("fish_shop", null, false, 28, 16, 0);
            put("pottery_shop", "r60_instrument_shop", false, 32, 16, 0);
            put("pottery_shop", "r60_clock_shop", false, 32, 20, 0);
            // 第四排与绿化
            put("row_house", null, false, 0, 24, 0);
            put("clock_tower", null, false, 8, 24, 0);
            put("big_tree", null, false, 12, 24, 0);
            put("bench", null, false, 14, 24, 0);
            put("lamp", null, false, 16, 24, 0);
            put("big_tree", null, false, 18, 24, 0);
            R116PutFishery(e, ox, oy, put, 22, 24);
            put("flower_shop", null, false, 28, 22, 0);
            put("bench", null, false, 32, 24, 0);
            put("big_tree", null, false, 28, 26, 0);
            put("lamp", null, false, 32, 26, 0);
            put("pottery_shop", null, false, 34, 24, 0);
        }

        private Dictionary<string, object> R116TexSummary()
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
                long d0; int d1, d2, d3;
                var dense = R61Stats(dt, out d0, out d1, out d2, out d3);
                dense["draw_calls_note"] = "player frame timing";
                rep["dense_render"] = dense;
                rep["dense_town"] = new Dictionary<string, object> { ["buildings"] = e.buildings.Count, ["origin"] = new[] { ox, oy } };

                int px = -1, py = -1;
                for (int y = 4; y < e.h - 5 && px < 0; y++)
                    for (int x = 4; x < e.w - 5; x++)
                    {
                        if (x >= ox && x < ox + 39 && y >= oy && y < oy + 27) continue;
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

        // -r5scenario r116_build -r116mode showcase|dense：构建后走游戏存档写出种子
        private IEnumerator RunR116Build()
        {
            string mode = (EconomyR3Mode.ArgValue("-r116mode") ?? "showcase").Trim().ToLowerInvariant();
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
            if (e == null || grid == null || gm == null) { Check("r116 build runtime", false); yield break; }
            R6SetFunds(e, 500000);
            r3.SyncHud();
            int ox = -1, oy = -1, target = 0, placed = 0;
            var failed = new List<string>();
            var ids = new List<string>();
            var frameCells = new List<Vector2Int>();
            bool dense = mode == "dense";
            Check("r116 build " + mode + " land", R114FindLandRect(e, 40, 28, out ox, out oy), "origin=" + ox + "," + oy);
            if (ox >= 0)
            {
                Action<string, string, bool, int, int, int> put = (id, skin, isTrue, x, y, rot) =>
                {
                    target++;
                    GameObject go = R114PlaceAny(e, id, skin, isTrue, ox + x, oy + y, rot);
                    if (go == null) { failed.Add((skin ?? id) + "@" + x + "," + y); return; }
                    placed++;
                    ids.Add(skin ?? id);
                    BuildingData d0 = go.GetComponent<BuildingInstance>() != null ? go.GetComponent<BuildingInstance>().GetBuildingData() : null;
                    frameCells.Add(new Vector2Int(ox + x, oy + y));
                    frameCells.Add(new Vector2Int(ox + x + (d0 != null ? d0.width : 1) - 1, oy + y + (d0 != null ? d0.height : 1) - 1));
                };
                Action<int, int, int> road = (x, y, rot) =>
                {
                    target++;
                    GameObject go = R114PlaceAny(e, "road", null, false, ox + x, oy + y, rot);
                    if (go == null) { failed.Add("road@" + x + "," + y); return; }
                    placed++;
                    frameCells.Add(new Vector2Int(ox + x, oy + y));
                    frameCells.Add(new Vector2Int(ox + x + 1, oy + y + 1));
                };
                if (dense) R116BuildDense(put, road);
                else R116BuildShowcase(put, road, e, ox, oy);
                liveEnsure(e, r3);
                yield return null;
                yield return null;
                foreach (R61Decoration dec in FindObjectsOfType<R61Decoration>(true))
                    if (dec != null) dec.ApplyState((dec.GetComponent<R56Storefront>() != null ? dec.GetComponent<R56Storefront>().State : 0) & 1);
                yield return null;
                Time.timeScale = 0f;
                R61SetLighting(0.30f);
                R114HideAllCanvases();
                if (frameCells.Count == 0) { frameCells.Add(new Vector2Int(ox, oy)); frameCells.Add(new Vector2Int(ox + 39, oy + 27)); }
                R114FrameBuildings(grid, frameCells, 2.0f);
                yield return null; yield return null; yield return WaitReal(0.3f);
                yield return ShotWin("r116_" + mode + "_town_clean.png");
                R114HideAllCanvases();
                R114ClearFlowLines();
                R114FlowLineRoot = new GameObject("R116BuildLines");
                foreach (ER3Building b in e.buildings)
                {
                    if (b == null || b == e.fountain) continue;
                    Vector3 a = grid.GetWorldPosition(b.x, b.y);
                    Vector3 b1 = grid.GetWorldPosition(b.x + (b.is_road ? 2 : b.w), b.y);
                    Vector3 c2 = grid.GetWorldPosition(b.x + (b.is_road ? 2 : b.w), b.y + (b.is_road ? 2 : b.h));
                    Vector3 d = grid.GetWorldPosition(b.x, b.y + (b.is_road ? 2 : b.h));
                    R114InspectOverlay.AddLoop(R114FlowLineRoot.transform, new[] { a, b1, c2, d },
                        b.is_road ? new Color(0.85f, 0.85f, 0.85f, 0.75f) : new Color(0.25f, 1f, 0.45f, 0.95f), 0.015f, 70004);
                }
                yield return null; yield return null; yield return WaitReal(0.25f);
                yield return ShotWin("r116_" + mode + "_town_grid.png");
                R114ClearFlowLines();
                yield return null; yield return WaitReal(0.2f);
                yield return ShotWin("r116_" + mode + "_town_final.png");
                gm.SaveGameState();
                yield return null;
                yield return WaitReal(0.3f);
                string savePath = SaveManager.GetSaveFilePath();
                Check("r116 build saved", File.Exists(savePath), savePath);
                var rep = new Dictionary<string, object>
                {
                    ["schema"] = "r116-build-1", ["mode"] = mode, ["origin"] = new[] { ox, oy },
                    ["target"] = target, ["placed"] = placed, ["failed"] = failed, ["ids"] = ids,
                    ["savePath"] = savePath, ["day"] = gm.day, ["buildings"] = e.buildings.Count,
                };
                R6Write("r116_build_" + mode + "_report.json", rep);
            }
            Check("r116 build " + mode + " placed", ox >= 0 && failed.Count == 0 && placed > 0, "placed=" + placed + "/" + target + " failed=" + string.Join(",", failed.ToArray()));
        }
    }
}
