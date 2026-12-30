using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R12.3.4: 36 formal construction combos, fixed-camera stage 1->2->3->complete, runtime restore checks.
    public partial class R5ScenarioRunner
    {
        private class R123ArtCombo
        {
            public string key, bid, vkey;
            public int orientation, variant, state;
            public List<Dictionary<string, object>> stages = new List<Dictionary<string, object>>();
        }

        private List<R123ArtCombo> R123ArtLoadConfig()
        {
            var list = new List<R123ArtCombo>();
            TextAsset ta = Resources.Load<TextAsset>("R123/construction_config");
            if (ta == null) return list;
            Dictionary<string, object> root = J.Obj(ER3Json.Parse(ta.text));
            var blds = J.Obj(root, "buildings");
            if (blds != null)
                foreach (var kv in blds)
                {
                    var d = J.Obj(kv.Value);
                    var arr = J.Arr(d, "sprites");
                    if (arr == null) continue;
                    var c = new R123ArtCombo { bid = kv.Key, vkey = "single", key = kv.Key, orientation = 0, variant = 0, state = 0 };
                    for (int i = 0; i < arr.Count; i++) c.stages.Add(J.Obj(arr[i]));
                    list.Add(c);
                }
            var vars = J.Obj(root, "variants");
            if (vars != null)
                foreach (var bkv in vars)
                {
                    var vd = J.Obj(bkv.Value);
                    if (vd == null) continue;
                    foreach (var vkv in vd)
                    {
                        string vk = vkv.Key;
                        if (!vk.StartsWith("v", StringComparison.Ordinal)) continue;
                        int v = 0, o = 0;
                        int us = vk.IndexOf('_');
                        if (us > 1) int.TryParse(vk.Substring(1, us - 1), out v);
                        if (us > 0 && vk.Length > us + 2) int.TryParse(vk.Substring(us + 2), out o);
                        var d = J.Obj(vkv.Value);
                        var arr = J.Arr(d, "sprites");
                        if (arr == null) continue;
                        var c = new R123ArtCombo { bid = bkv.Key, vkey = vk, key = bkv.Key + "|" + vk, orientation = o, variant = v, state = v * 2 + o };
                        for (int i = 0; i < arr.Count; i++) c.stages.Add(J.Obj(arr[i]));
                        list.Add(c);
                    }
                }
            return list;
        }

        private IEnumerator RunR123ConstArt()
        {
            string subDir = Path.Combine(outDir, "const_art");
            Directory.CreateDirectory(subDir);
            yield return WaitActive(30f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r123 const runtime", false); yield break; }
            if (cam == null) cam = Camera.main;
            yield return PrepareDay(9);
            r3 = EconomyR3Runtime.Instance;
            ER3Engine live = r3.engine;
            live.manual = true;
            R6SetFunds(live, 400000);
            r3.SyncHud();
            Time.timeScale = 0f;
            R61SetLighting(0.68f);
            yield return null;

            List<R123ArtCombo> combos = R123ArtLoadConfig();
            Check("r123 const config combos 36", combos.Count == 36, "count=" + combos.Count);
            Check("r123 const config every combo 3 stages", combos.TrueForAll(c => c.stages.Count == 3),
                string.Join(",", combos.FindAll(c => c.stages.Count != 3).ConvertAll(c => c.key)));
            BuildManager bm = BuildManager.Instance;
            GridSystem grid = bm.GetGrid();

            // Day-boundary open shop conservation (engine rule regression)
            ER3Engine fresh = new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: 1, init_fountain: true);
            fresh.manual = true;
            int sx, sy;
            bool freshPlaced = R61FindFreeCellNear(fresh, "stall", 0, 31, 56, out sx, out sy)
                && fresh.Place("stall", sx, sy, active: true, quiet: true) != null;
            ER3Building freshStall = null;
            foreach (var b in fresh.buildings) if (b.bid == "stall") { freshStall = b; break; }
            bool freshOpen = false;
            double freshWaste = 0, freshSold = 0;
            int dayAtEnd = 0;
            if (freshPlaced && freshStall != null)
            {
                int ds = (int)Math.Round(fresh.rules.day_seconds);
                for (int i = 0; i < ds - 10; i++) fresh.Tick();
                var rr = fresh.Restock(freshStall.uid);
                freshOpen = rr != null && J.Bool(rr, "ok") && freshStall.shop_phase == 1 && freshStall.lot_goods > 0;
                for (int i = 0; i < 10 + ds + 5; i++) { if (fresh.day <= 2) fresh.Tick(); }
                dayAtEnd = fresh.day;
                var last = fresh.daily.Count > 0 ? fresh.daily[fresh.daily.Count - 1] : null;
                if (last != null) { freshWaste = J.Num(last, "waste", 0); freshSold = J.Num(last, "sold", 0); }
            }
            Check("r123 const day-boundary open shop conservation", freshPlaced && freshOpen && dayAtEnd >= 3,
                "placed=" + freshPlaced + " open=" + freshOpen + " day=" + dayAtEnd + " sold=" + freshSold.ToString("0.###") + " waste=" + freshWaste.ToString("0.###"));

            var rows = new List<Dictionary<string, object>>();
            var stageTally = new Dictionary<int, int>();
            int okStages = 0, okRestore = 0, okOrder = 0, okVariant = 0, combosDone = 0;
            float spanBase = 0f;
            Vector3 worldMin = new Vector3(1e9f, 1e9f, 0f), worldMax = new Vector3(-1e9f, -1e9f, 0f);
            bool haveBase = false;

            for (int ci = 0; ci < combos.Count; ci++)
            {
                R123ArtCombo c = combos[ci];
                int rot = c.orientation;
                int px, py;
                bool found = R61FindFreeCellNear(live, c.bid, rot, 31, 56, out px, out py);
                ER3Building b = null;
                GameObject go = null;
                BuildingInstance inst = null;
                R56Storefront store = null;
                if (found)
                {
                    b = live.Place(c.bid, px, py, quiet: true, rot: rot);
                    if (b != null)
                    {
                        b.stage_until = 0;
                        live.EnsureComputed();
                        go = R61SpawnVisual(b);
                        inst = go != null ? go.GetComponent<BuildingInstance>() : null;
                        if (inst != null)
                        {
                            store = inst.GetComponent<R56Storefront>();
                            if (store != null) store.SetState(c.state);
                            if (store == null && c.bid.StartsWith("r56_", StringComparison.Ordinal)) store = null;
                            r3.SyncAllVisuals();
                            yield return null;
                        }
                    }
                }

                var row = new Dictionary<string, object>
                {
                    ["key"] = c.key, ["bid"] = c.bid, ["vkey"] = c.vkey,
                    ["orientation"] = c.orientation, ["variant"] = c.variant, ["state"] = c.state,
                };
                bool placedOk = b != null && inst != null;
                if (!placedOk)
                {
                    Check("r123 const " + c.key + " placed", false, "found=" + found + " bid=" + c.bid + " rot=" + rot);
                    rows.Add(row);
                    if (go != null) Destroy(go);
                    if (b != null) live.Demolish(b.uid, true);
                    continue;
                }
                combosDone++;
                SpriteRenderer main = inst.GetComponent<SpriteRenderer>();
                Sprite originalSprite = main != null ? main.sprite : null;
                string originalName = originalSprite != null ? originalSprite.name : "";
                int stagesCount = b.build_stages;
                int expectedStages = live.ManualRules.StagesFor(c.bid, b.w * b.h);
                bool stagesOk = stagesCount == expectedStages && stagesCount >= 2 && stagesCount <= 5;
                if (stageTally.ContainsKey(stagesCount)) stageTally[stagesCount]++; else stageTally[stagesCount] = 1;
                bool orderOk = true;
                bool restoreOk = false;
                bool variantOk = store != null ? (store.Orientation == c.orientation && store.Variant == c.variant) : true;
                string observedStages = "";
                float maxScaleJump = 0f; float prevScale = -1f;
                float anchorErrMax = 0f;
                var shots = new List<string>();

                // fixed camera based on footprint box
                Vector3 p0 = grid.GetWorldPosition(px, py), p1 = grid.GetWorldPosition(px + b.w, py);
                Vector3 p2 = grid.GetWorldPosition(px + b.w, py + b.h), p3 = grid.GetWorldPosition(px, py + b.h);
                float wx0 = Mathf.Min(Mathf.Min(p0.x, p1.x), Mathf.Min(p2.x, p3.x));
                float wx1 = Mathf.Max(Mathf.Max(p0.x, p1.x), Mathf.Max(p2.x, p3.x));
                float wy0 = Mathf.Min(Mathf.Min(p0.y, p1.y), Mathf.Min(p2.y, p3.y));
                float wy1 = Mathf.Max(Mathf.Max(p0.y, p1.y), Mathf.Max(p2.y, p3.y));
                float aspect = 16f / 9f;
                float cx = (wx0 + wx1) * 0.5f, cy = (wy0 + wy1) * 0.5f;
                float ortho = Mathf.Max((wx1 - wx0) * 0.5f / aspect, (wy1 - wy0) * 0.5f) * 2.6f;
                cam.orthographic = true;
                cam.transform.position = new Vector3(cx, cy, -10f);
                cam.orthographicSize = ortho;
                cam.aspect = aspect;
                int shotW = c.bid == "grocery" ? 1280 : 960;
                int shotH = c.bid == "grocery" ? 720 : 540;
                string filePrefix = c.bid + "__" + c.vkey;
                yield return null;

                for (int s = 0; s <= stagesCount; s++)
                {
                    if (s > 0)
                    {
                        b.stage_until = 0;
                        var adv = live.AdvanceStage(b.uid);
                        bool advOk = adv != null && J.Bool(adv, "ok");
                        if (!advOk) orderOk = false;
                        live.EnsureComputed();
                        r3.SyncAllVisuals();
                        yield return null;
                    }
                    int imgIdx = Mathf.Min(s, c.stages.Count - 1);
                    string wantStage = s < stagesCount ? J.Str(c.stages[imgIdx], "sprite", "") : "";
                    Transform child = inst.transform.Find("[R123Construction]");
                    SpriteRenderer childSr = child != null ? child.GetComponent<SpriteRenderer>() : null;
                    bool childActive = child != null && child.gameObject.activeInHierarchy && childSr != null && childSr.enabled;
                    if (s < stagesCount)
                    {
                        Sprite want = wantStage.Length > 0 ? Resources.Load<Sprite>(wantStage) : null;
                        bool match = childActive && childSr.sprite == want && b.build_stage == s && b.state == 0;
                        if (!match) orderOk = false;
                        if (!childActive || childSr.sprite != want) orderOk = false;
                        if (childActive) { observedStages += (childSr.sprite != null ? childSr.sprite.name : "null") + ";"; }
                        if (childActive)
                        {
                            float sc = child.localScale.x;
                            if (prevScale > 0f) maxScaleJump = Mathf.Max(maxScaleJump, Mathf.Abs(sc / prevScale - 1f));
                            prevScale = sc;
                            var an = J.Arr(c.stages[imgIdx], "anchor");
                            float axv = an != null && an.Count >= 2 ? (float)J.Num(an[0], 0.5) : 0.5f;
                            float ayv = an != null && an.Count >= 2 ? (float)J.Num(an[1], 0.04) : 0.04f;
                            Rect rect = childSr.sprite != null ? childSr.sprite.rect : new Rect();
                            float ppu = childSr.sprite != null ? childSr.sprite.pixelsPerUnit : 100f;
                            float wu = rect.width / ppu * sc, hu = rect.height / ppu * sc;
                            Vector3 anchorLocal = new Vector3((axv - 0.5f) * wu, (ayv - 0.5f) * hu, 0f);
                            Vector3 target = main != null && main.transform != inst.transform ? inst.transform.InverseTransformPoint(main.transform.position) : Vector3.zero;
                            Vector3 anchorLocalActual = child.localPosition + anchorLocal;
                            anchorErrMax = Mathf.Max(anchorErrMax, (anchorLocalActual - target).magnitude);
                        }
                    }
                    else
                    {
                        restoreOk = b.state == 1 && b.build_stage == b.build_stages && !childActive
                            && main != null && main.enabled && main.sprite == originalSprite && main.sprite != null;
                        if (main != null && main.flipX) restoreOk = false;
                    }
                    if (s < stagesCount && main != null && main.enabled) orderOk = false;
                    string label = s < stagesCount ? ("stage" + (s + 1)) : "complete";
                    string shot = filePrefix + "__" + label + ".png";
                    yield return R61CaptureRaw("const_art/" + shot, shotW, shotH);
                    shots.Add(shot);

                    if (s == stagesCount)
                    {
                        Renderer r = inst.GetComponentInChildren<Renderer>();
                        if (r != null)
                        {
                            if (!haveBase) { spanBase = r.bounds.size.x; worldMin = r.bounds.min; worldMax = r.bounds.max; haveBase = true; }
                        }
                    }
                }
                string mainAfter = main != null && main.sprite != null ? main.sprite.name : "";
                if (store != null)
                {
                    string expect = store.spritePrefix + "_v" + c.variant + "_o" + c.orientation;
                    if (!variantOk || !(mainAfter == expect || mainAfter == expect + "_r114")) variantOk = false;
                }
                if (mainAfter != originalName) restoreOk = false;
                bool comboOk = stagesOk && orderOk && restoreOk && variantOk;
                if (stagesOk) okStages++;
                if (orderOk) okOrder++;
                if (restoreOk) okRestore++;
                if (variantOk) okVariant++;
                row["build_stages"] = stagesCount;
                row["expected_stages"] = expectedStages;
                row["observed_stage_sprites"] = observedStages;
                row["stages_ok"] = stagesOk;
                row["order_ok"] = orderOk;
                row["restore_ok"] = restoreOk;
                row["variant_ok"] = variantOk;
                row["original_sprite"] = originalName;
                row["completion_sprite"] = mainAfter;
                row["max_scale_jump"] = Math.Round(maxScaleJump, 4);
                row["anchor_err_max"] = Math.Round(anchorErrMax, 5);
                row["ortho"] = Math.Round(ortho, 3);
                row["shots"] = shots;
                rows.Add(row);
                Check("r123 const " + c.key, comboOk,
                    "placed=" + placedOk + " stages=" + stagesCount + " order=" + orderOk + " observed=" + observedStages
                    + " restore=" + restoreOk + " variant=" + variantOk + " sprite=" + originalName + "->" + mainAfter
                    + " scaleJump=" + maxScaleJump.ToString("0.###") + " anchorErr=" + anchorErrMax.ToString("0.####"));

                r3.EngineDemolish(inst);
                grid.ClearObjectArea(px, py, b.w, b.h);
                Destroy(go);
                yield return null;
            }

            Check("r123 const all 36 combos processed", combosDone == 36, "done=" + combosDone);
            Check("r123 const runtime summary", okStages == 36 && okOrder == 36 && okRestore == 36 && okVariant == 36,
                "stages=" + okStages + " order=" + okOrder + " restore=" + okRestore + " variant=" + okVariant);
            var root = new Dictionary<string, object>
            {
                ["combos"] = rows,
                ["combo_count"] = combos.Count,
                ["processed"] = combosDone,
                ["stages_ok"] = okStages,
                ["order_ok"] = okOrder,
                ["restore_ok"] = okRestore,
                ["variant_ok"] = okVariant,
                ["stage_tally"] = stageTally,
                ["day_boundary_fresh_day"] = dayAtEnd,
                ["resolution_grocery"] = "1280x720",
                ["resolution_others"] = "960x540",
            };
            try { File.WriteAllText(Path.Combine(outDir, "const_art_runtime.json"), ER3Json.Write(root, true), new UTF8Encoding(false)); } catch { }
            R61SetLighting(-1f);
            Time.timeScale = 1f;
        }
    }
}
