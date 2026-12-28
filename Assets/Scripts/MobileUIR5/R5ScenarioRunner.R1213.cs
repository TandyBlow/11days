using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Day10R7;
using UnityEngine;
using D10 = Day10;

namespace MobileUIR5
{
    // R12.1.3 runtime verification: reworked art matrix, R73 house doors/resident exit, pottery continuity.
    public partial class R5ScenarioRunner
    {
        static readonly string[] R1213Map =
        {
            "R01|apartment|SE|damaged;critical", "R02|bakery|SE|damaged;critical", "R03|bakery|SE|ruin;ruin_smolder",
            "R04|r56_cafe_v1|SW|damaged;critical", "R05|coastal_restaurant|SE|damaged;critical",
            "R06|r56_fish_shop_v1|SE|damaged;critical", "R07|r56_fish_shop_v1|SW|damaged;critical",
            "R08|r56_fish_shop_v2|SE|damaged;critical", "R09|r56_fish_shop_v2|SW|damaged;critical",
            "R10|garden_cabin|SE|damaged;critical", "R11|garden_cabin|SE|ruin;ruin_smolder",
            "R12|pottery_shop|SE|damaged;critical", "R13|r59_color_terrace|SE|damaged;critical",
            "R14|r59_color_terrace|SW|damaged;critical", "R15|r60_flower_cart|SE|damaged;critical",
            "R16|r60_flower_cart|SW|damaged;critical", "R17|r60_vegetable_stall|SE|damaged;critical",
            "R18|r60_vegetable_stall|SW|damaged;critical", "R19|row_house|SE|damaged;critical",
            "R20|stall|SE|damaged;critical", "R21|stall|SE|ruin;ruin_smolder",
            "R22|stilt_house|SE|damaged;critical", "R23|stone_house|SE|damaged;critical",
        };

        static string R1213ExpectedFile(string rid, string state, string dir)
        {
            return "d10_destroy_" + rid + "_" + state + "_" + dir + "_000.png";
        }

        bool R1213ResourceOk(string res, string rid, string state, string dir)
        {
            res = (res ?? "").Replace('\\', '/');
            if (res.EndsWith(R1213ExpectedFile(rid, state, dir))) return true;
            if (state != "ruin" && state != "ruin_smolder") return false;
            var seq = r8w != null && r8w.collapseSeq != null ? r8w.collapseSeq.Find(rid, dir) : null;
            if (seq == null) return false;
            return res.EndsWith(seq.frames[seq.LastIndex].path.Replace('\\', '/'));
        }

        bool r1213ShotHouses;
        string r1213ShotDir;

        void R1213CleanView()
        {
            if (r8c == null || r8w == null) return;
            if (r8c.hud != null) r8c.hud.enabled = false;
            if (r8c.debug != null) r8c.debug.enabled = false;
            if (r8c.cameraDirector != null) r8c.cameraDirector.enabled = false;
            if (cam != null)
            {
                CameraController cc = cam.GetComponent<CameraController>();
                if (cc != null) cc.enabled = false;
            }
            foreach (Canvas c in FindObjectsOfType<Canvas>(true)) if (c != null && c.gameObject.activeSelf) c.gameObject.SetActive(false);
            r8c.suspendPerf = true;
        }

        IEnumerator R1213Shot(string rel)
        {
            if (string.IsNullOrEmpty(r1213ShotDir)) yield break;
            string path = Path.Combine(r1213ShotDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            yield return new WaitForEndOfFrame();
            Texture2D tex = null;
            try
            {
                tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null) File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            catch (Exception e) { Debug.LogWarning("[R1213Shot] " + rel + ": " + e.Message); }
            finally { if (tex != null) Destroy(tex); }
            yield return null;
        }

        static bool R1213TargetHouse(string key, string dir)
        {
            switch (key)
            {
                case "r59_white_stone_cottage":
                case "r59_flower_vine_cabin":
                case "r59_color_terrace":
                    return dir == "SE" || dir == "SW";
                case "base_r53_warp04":
                case "base_ta_resident_03":
                case "base_ta_resident_04":
                case "base_r54_green_house":
                case "base_ta_resident_02":
                    return dir == "SE";
            }
            return false;
        }

        static string R1213Str(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) && v != null ? v.ToString() : "";
        }

        static int R1213Int(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToInt32(v) : -1;
        }

        static bool R1213Bool(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) && v is bool && (bool)v;
        }

        static Vector3 R1213Vec(Dictionary<string, object> d, string k)
        {
            var a = d != null && d.ContainsKey(k) ? d[k] as List<object> : null;
            if (a == null || a.Count < 2) return Vector3.zero;
            return new Vector3(Convert.ToSingle(a[0]), Convert.ToSingle(a[1]), 0f);
        }

        Dictionary<string, object> R1213Resident(int id)
        {
            foreach (var r in r8w.InspectResidentViews())
                if (R1213Int(r, "id") == id) return r;
            return null;
        }

        bool R1213PathHitsOther(List<object> samples, int house, out string hitNote)
        {
            hitNote = "";
            foreach (object o in samples)
            {
                var s = o as Dictionary<string, object>;
                if (s == null) continue;
                Vector3 pc = R1213Vec(s, "posCell");
                int cx = Mathf.FloorToInt(pc.x), cy = Mathf.FloorToInt(pc.y);
                for (int bi = 0; bi < r8c.snap.buildings.Count; bi++)
                {
                    if (bi == house) continue;
                    var b = r8c.snap.buildings[bi];
                    if (b.kind == D10.BuildingKind.Road || b.kind == D10.BuildingKind.Decoration) continue;
                    if (cx >= b.x && cx < b.x + b.w && cy >= b.y && cy < b.y + b.h)
                    {
                        hitNote = "cell " + cx + "," + cy + " inside building " + bi + " " + b.baseId;
                        return true;
                    }
                }
            }
            return false;
        }

        int R1213FindBuilding(string rid, string dir, out bool flipped)
        {
            flipped = false;
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                var b = r8c.snap.buildings[i];
                if (b.kind == D10.BuildingKind.Road) continue;
                if (r8w.buildingArt.ResolveRid(b.styleId, b.uid, b.baseId, b.rot) != rid) continue;
                if (R7BuildingArtLibrary.DirectionFor(b) == dir) return i;
            }
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                var b = r8c.snap.buildings[i];
                if (b.kind == D10.BuildingKind.Road) continue;
                if (r8w.buildingArt.ResolveRid(b.styleId, b.uid, b.baseId, b.rot) != rid) continue;
                if (r8w.InspectSetDir(i, dir))
                {
                    var info = r8w.InspectInfo(i, r8ViewTime);
                    if (info != null && (info["dir"] as string) == dir) { flipped = true; return i; }
                }
            }
            return -1;
        }

        IEnumerator R1213Matrix(List<object> rows, List<string> fails)
        {
            int miss0 = r8w.MissingDamageCount, missR0 = r8w.MissingRuinCount, fb0 = r8w.FallbackRuinCount, artMiss0 = r8w.buildingArt.MissingCount;
            foreach (string spec in R1213Map)
            {
                string[] p = spec.Split('|');
                string req = p[0], rid = p[1], dir = p[2];
                bool flipped;
                int bi = R1213FindBuilding(rid, dir, out flipped);
                if (bi < 0)
                {
                    rows.Add(new Dictionary<string, object> { ["req_id"] = req, ["rid"] = rid, ["dir"] = dir, ["pass"] = false, ["error"] = "no runtime building" });
                    fails.Add(req + " no runtime building for " + rid + "#" + dir);
                    continue;
                }
                int origRot = r8c.snap.buildings[bi].rot;
                foreach (string st in p[3].Split(';'))
                {
                    r8w.InspectResetAll();
                    int missA = r8w.MissingDamageCount, missRA = r8w.MissingRuinCount, fbA = r8w.FallbackRuinCount;
                    bool applied = r8w.InspectApplyState(bi, st);
                    Dictionary<string, object> info = null;
                    for (int guard = 0; guard < 80; guard++)
                    {
                        R8TickAt(r8ViewTime);
                        info = r8w.InspectInfo(bi, r8ViewTime);
                        if (applied && info != null && (info["state"] as string) == st && !(bool)info["fallback"]
                            && !string.IsNullOrEmpty(info["resource"] as string) && R1213ResourceOk(info["resource"] as string, rid, st, dir))
                            break;
                        yield return null;
                    }
                    string res = info != null ? (info["resource"] as string ?? "") : "";
                    bool ok = applied && info != null && (info["state"] as string) == st
                        && !(bool)info["fallback"] && R1213ResourceOk(res, rid, st, dir)
                        && (info["dir"] as string) == dir && (info["rid"] as string) == rid
                        && r8w.MissingDamageCount == missA && r8w.MissingRuinCount == missRA && r8w.FallbackRuinCount == fbA;
                    if (!ok) fails.Add(req + " " + rid + "#" + dir + "#" + st + " state=" + (info != null ? info["state"] : "null")
                        + " res=" + res + " fallback=" + (info != null && (bool)info["fallback"]) + " dir=" + (info != null ? info["dir"] : "null"));
                    rows.Add(new Dictionary<string, object>
                    {
                        ["req_id"] = req, ["rid"] = rid, ["dir"] = dir, ["state"] = st, ["pass"] = ok,
                        ["building_index"] = bi, ["flipped_to_dir"] = flipped, ["resolved_rid"] = info != null ? info["rid"] : null,
                        ["resolved_dir"] = info != null ? info["dir"] : null, ["resolved_state"] = info != null ? info["state"] : null,
                        ["resource"] = res, ["expected_file"] = R1213ExpectedFile(rid, st, dir),
                        ["fallback"] = info != null && (bool)info["fallback"],
                        ["missing_damage_delta"] = r8w.MissingDamageCount - missA, ["missing_ruin_delta"] = r8w.MissingRuinCount - missRA,
                        ["fallback_delta"] = r8w.FallbackRuinCount - fbA,
                    });
                    if (!ok) { yield return null; }
                }
                if (flipped) { r8w.InspectSetDir(bi, (origRot & 1) == 0 ? "SE" : "SW"); }
                r8w.InspectResetAll();
            }
            r8w.InspectResetAll();
            Check("R1213 runtime matrix all 23/46 resolved without fallback",
                fails.Count == 0 && rows.Count == 46 && r8w.MissingDamageCount == miss0 && r8w.MissingRuinCount == missR0
                && r8w.FallbackRuinCount == fb0 && r8w.buildingArt.MissingCount == artMiss0,
                "rows=" + rows.Count + " fails=" + fails.Count + " miss=" + r8w.MissingDamageCount + "/" + r8w.MissingRuinCount + "/" + r8w.FallbackRuinCount);
        }

        IEnumerator R1213Pottery(Dictionary<string, object> report, List<string> fails)
        {
            bool flipped;
            int bi = R1213FindBuilding("pottery_shop", "SE", out flipped);
            if (bi < 0) { fails.Add("pottery building missing"); Check("R1213 pottery runtime building", false, "missing"); yield break; }
            r8w.InspectResetAll();
            double t0 = 5000.0;
            bool started = r8w.InspectCollapse(bi, false, t0);
            var steps = new List<object>();
            Func<double, int, Dictionary<string, object>> sample = (dt, expectedFrame) =>
            {
                R8TickAt(t0 + dt);
                var info = r8w.InspectInfo(bi, t0 + dt);
                string res = info != null ? (info["resource"] as string ?? "") : "";
                bool ok = info != null && Convert.ToInt32(info["frame"]) == expectedFrame && Convert.ToInt32(info["lastFrame"]) == 32
                    && !(bool)info["fallback"];
                steps.Add(new Dictionary<string, object>
                {
                    ["dt"] = dt, ["expected_frame"] = expectedFrame, ["frame"] = info != null ? info["frame"] : null,
                    ["last_frame"] = info != null ? info["lastFrame"] : null, ["timestamp"] = info != null ? info["timestamp"] : null,
                    ["collapse_state"] = info != null ? info["collapseState"] : null, ["resource"] = res,
                    ["overlay_active"] = info != null && (bool)info["overlayActive"], ["originals_hidden"] = info != null && (bool)info["originalsHidden"],
                    ["fallback"] = info != null && (bool)info["fallback"], ["pass"] = ok,
                });
                return info;
            };
            sample(0.0, 0);
            sample(0.1667, 1);
            var midInfo = sample(2.8834, 32);
            var holdInfo = sample(3.2, 32);
            string res0 = ((steps[0] as Dictionary<string, object>)["resource"] as string ?? "").Replace('\\', '/');
            string res1 = ((steps[1] as Dictionary<string, object>)["resource"] as string ?? "").Replace('\\', '/');
            string resEnd = ((steps[2] as Dictionary<string, object>)["resource"] as string ?? "").Replace('\\', '/');
            bool okAll = started && res0.EndsWith("pottery_shop_SE/0001.png") && res1.EndsWith("pottery_shop_SE/0011.png")
                && resEnd.EndsWith("pottery_shop_SE/0174.png") && holdInfo != null && Convert.ToInt32(holdInfo["frame"]) == 32
                && Convert.ToInt32(holdInfo["collapseState"]) == 2 && (bool)holdInfo["overlayActive"] && (bool)holdInfo["originalsHidden"]
                && r8w.MissingRuinCount == 0 && r8w.FallbackRuinCount == 0;
            if (!okAll) fails.Add("pottery runtime continuity: " + res0 + " / " + res1 + " / " + resEnd);
            report["pottery_runtime"] = new Dictionary<string, object>
            {
                ["building_index"] = bi, ["started"] = started, ["steps"] = steps, ["final_frame"] = holdInfo != null ? holdInfo["frame"] : null,
                ["final_state"] = holdInfo != null ? holdInfo["state"] : null, ["duration"] = holdInfo != null ? holdInfo["duration"] : null,
                ["collision_fallback"] = r8w.FallbackRuinCount, ["missing_ruin"] = r8w.MissingRuinCount,
            };
            Check("R1213 pottery runtime first/second/final frame continuity", okAll, res0 + " | " + res1 + " | " + resEnd);
            r8w.InspectResetAll();
            yield return null;
        }

        IEnumerator R1213Houses(Dictionary<string, object> report, List<string> fails)
        {
            r8w.InspectResetAll();
            var houseList = r8w.InspectHouses();
            var cases = new List<object>();
            int okCount = 0, total = 0;
            int caseIdx = 0;
            foreach (var h in houseList)
            {
                int bi = R1213Int(h, "index");
                string key = R1213Str(h, "key");
                string dir = R1213Str(h, "dir");
                var doors = h["doors"] as List<object>;
                int doorCount = doors != null ? doors.Count : 0;
                if (doorCount <= 0) { fails.Add("house no doors " + bi + " " + key); continue; }
                Vector3 anchor = R1213Vec(h, "anchor");
                Camera mainCam = cam != null ? cam : Camera.main;
                for (int di = 0; di < doorCount; di++)
                {
                    total++;
                    caseIdx++;
                    D10.Monster pick = null;
                    foreach (var m in r8c.sim.monsters)
                    {
                        if (m.houseBuilding != bi) continue;
                        int md = ((m.seqInHouse % doorCount) + doorCount) % doorCount;
                        if (md == di) { pick = m; break; }
                    }
                    if (pick == null) { fails.Add("no resident for house " + bi + " door " + di); continue; }
                    int id = pick.id;
                    var dl = doors[di] as List<object>;
                    Vector3 doorW = dl != null && dl.Count >= 2 ? new Vector3(Convert.ToSingle(dl[0]), Convert.ToSingle(dl[1]), 0f) : Vector3.zero;
                    r8w.InspectResetAll();
                    bool opened = r8w.InspectApplyState(bi, "open");
                    if (r1213ShotHouses && mainCam != null)
                        R8ApplyCamera(new Vector3(anchor.x, anchor.y + 0.45f, 0f), 2.0f);
                    R8TickAt(1000.0 + caseIdx * 10.0);
                    var openInfo = r8w.InspectInfo(bi, 1000.0 + caseIdx * 10.0);
                    bool openOk = opened && openInfo != null && (openInfo["houseState"] as string) == "open";
                    bool shotThis = r1213ShotHouses && R1213TargetHouse(key, dir);
                    if (shotThis) yield return R1213Shot("houses/" + key + "_" + dir + "_d" + di + "_00_open.png");
                    double t0 = 1000.0 + caseIdx * 10.0;
                    double tEnd = t0 + 0.5;
                    var onset = new Dictionary<string, object> { ["type"] = "onset", ["id"] = id, ["house"] = bi, ["t"] = t0, ["t1"] = tEnd };
                    r8w.HandleEvent(onset);
                    r8w.Tick(t0, t0, true, 1f, 0);
                    var samples = new List<object>();
                    Action<double, string> take = (vt, label) =>
                    {
                        r8w.Tick(vt, vt, true, 1f, 0);
                        var rv = R1213Resident(id);
                        if (rv == null) return;
                        Vector3 pos = R1213Vec(rv, "pos");
                        Vector3 sp = mainCam != null ? mainCam.WorldToScreenPoint(pos) : Vector3.zero;
                        samples.Add(new Dictionary<string, object>
                        {
                            ["label"] = label, ["t"] = vt, ["mode"] = rv["mode"], ["ghost"] = rv["ghost"],
                            ["door_idx"] = rv["doorIdx"], ["pos"] = rv["pos"], ["pos_cell"] = rv["posCell"],
                            ["screen"] = new List<object> { Math.Round(sp.x, 1), Math.Round(sp.y, 1) },
                            ["door_distance"] = rv["doorDistance"], ["pos_on_road"] = rv["posOnRoad"],
                            ["sprite"] = rv["sprite"], ["house_open"] = rv["houseOpen"], ["house_empty"] = rv["houseEmpty"],
                        });
                    };
                    take(t0, "onset_first_frame");
                    if (shotThis) yield return R1213Shot("houses/" + key + "_" + dir + "_d" + di + "_01_first.png");
                    take(t0 + 0.15, "leaving_door");
                    if (shotThis) yield return R1213Shot("houses/" + key + "_" + dir + "_d" + di + "_02_leaving.png");
                    take(tEnd, "onset_end");
                    var rvEnd = R1213Resident(id);
                    Vector3 toW = rvEnd != null ? R1213Vec(rvEnd, "to") : Vector3.zero;
                    // real sim entrance cell for this resident's house slot
                    int flat = -1;
                    if (r8c.sim.L != null && pick.houseSlot >= 0 && pick.houseSlot < r8c.sim.L.houses.Count)
                        flat = r8c.sim.L.houses[pick.houseSlot].entranceFlat;
                    float ex = flat >= 0 ? (float)(r8c.sim.L.X(flat) + 0.5) : Mathf.Round(toW.x);
                    float ey = flat >= 0 ? (float)(r8c.sim.L.Y(flat) + 0.5) : Mathf.Round(toW.y);
                    if (flat >= 0 && pick.cell < 0) pick.cell = flat;
                    var spawn = new Dictionary<string, object>
                    {
                        ["type"] = "spawn", ["id"] = id, ["house"] = bi, ["t"] = tEnd,
                        ["pos"] = new List<object> { (double)ex, (double)ey },
                        ["variant"] = new Dictionary<string, object> { ["profession"] = pick.profession ?? "" },
                    };
                    r8w.HandleEvent(spawn);
                    take(tEnd, "spawn_on_road");
                    if (shotThis) yield return R1213Shot("houses/" + key + "_" + dir + "_d" + di + "_03_road.png");
                    var emptyEv = new Dictionary<string, object> { ["type"] = "house", ["house"] = bi, ["state"] = "empty", ["t"] = tEnd + 0.1 };
                    r8w.HandleEvent(emptyEv);
                    yield return new WaitForSecondsRealtime(0.12f);
                    take(tEnd + 0.2, "house_empty");
                    if (shotThis) yield return R1213Shot("houses/" + key + "_" + dir + "_d" + di + "_04_empty.png");
                    var rvFirst = samples.Count > 0 ? samples[0] as Dictionary<string, object> : null;
                    var rvMid = samples.Count > 1 ? samples[1] as Dictionary<string, object> : null;
                    var rvSpawn = samples.Count > 3 ? samples[3] as Dictionary<string, object> : null;
                    var rvEmpty = samples.Count > 4 ? samples[4] as Dictionary<string, object> : null;
                    double dFirst = rvFirst != null ? Convert.ToDouble(rvFirst["door_distance"]) : 99;
                    double dMid = rvMid != null ? Convert.ToDouble(rvMid["door_distance"]) : 0;
                    bool firstOk = rvFirst != null && (rvFirst["mode"] as string) == "onset" && (bool)rvFirst["ghost"]
                        && R1213Int(rvFirst, "door_idx") == di && dFirst <= 0.05 && Vector3.Distance(R1213Vec(rvFirst, "pos"), doorW) <= 0.05;
                    bool leaveOk = rvMid != null && dMid > dFirst + 0.01;
                    bool roadOk = rvSpawn != null && (rvSpawn["mode"] as string) == "walk" && !(bool)rvSpawn["ghost"]
                        && (bool)rvSpawn["pos_on_road"];
                    bool emptyOk = rvEmpty != null && (bool)rvEmpty["house_empty"];
                    string hitNote;
                    bool hitOther = R1213PathHitsOther(samples, bi, out hitNote);
                    bool pathOk = !hitOther;
                    bool ok = openOk && firstOk && leaveOk && roadOk && emptyOk && pathOk;
                    if (ok) okCount++; else fails.Add("house " + bi + " " + key + "#" + dir + " door " + di + " open=" + openOk + " first=" + firstOk + " leave=" + leaveOk + " road=" + roadOk + " empty=" + emptyOk + " path=" + pathOk + " " + hitNote);
                    cases.Add(new Dictionary<string, object>
                    {
                        ["pass"] = ok, ["building_index"] = bi, ["house_key"] = key, ["dir"] = dir, ["door_idx"] = di, ["door_count"] = doorCount,
                        ["resident_id"] = id, ["seq_in_house"] = pick.seqInHouse, ["house_slot"] = pick.houseSlot,
                        ["anchor"] = new List<object> { Math.Round(anchor.x, 4), Math.Round(anchor.y, 4) },
                        ["door_world"] = new List<object> { Math.Round(doorW.x, 4), Math.Round(doorW.y, 4) },
                        ["house_open"] = openOk, ["first_at_door"] = firstOk, ["left_door"] = leaveOk, ["reached_road"] = roadOk,
                        ["house_empty"] = emptyOk, ["path_hits_other"] = hitOther, ["path_hit_note"] = hitNote,
                        ["entrance_flat"] = flat, ["entrance_pos"] = new List<object> { ex, ey },
                        ["samples"] = samples,
                    });
                }
            }
            report["houses"] = new Dictionary<string, object>
            {
                ["house_count"] = houseList.Count, ["door_cases"] = total, ["pass_count"] = okCount, ["fail_count"] = total - okCount,
                ["cases"] = cases,
            };
            Check("R1213 all house doors resident exit verified", houseList.Count >= 11 && total >= 17 && okCount == total,
                "houses=" + houseList.Count + " doors=" + okCount + "/" + total + " fails=" + fails.Count);
            r8w.InspectResetAll();
            r8w.InspectResidentViews();
            yield return null;
        }

        IEnumerator R1213TownWide(string fileName)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var b in r8c.snap.buildings)
            {
                if (b.kind == D10.BuildingKind.Road) continue;
                Vector3 p = r8w.CellToWorld(b.x + b.w * 0.5, b.y + b.h * 0.5);
                minX = Mathf.Min(minX, p.x - 1.2f); maxX = Mathf.Max(maxX, p.x + 1.2f);
                minY = Mathf.Min(minY, p.y - 1.2f); maxY = Mathf.Max(maxY, p.y + 1.6f);
            }
            float aspect = cam != null && cam.aspect > 0.1f ? cam.aspect : 16f / 9f;
            float h = maxY - minY, w = maxX - minX;
            float ortho = Mathf.Max(h * 0.5f, w * 0.5f / aspect) * 1.08f;
            R8ApplyCamera(new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f), ortho);
            R8TickAt(r8ViewTime);
            yield return R1213Shot(fileName);
        }

        IEnumerator RunR1213Shots()
        {
            yield return R1212Begin();
            if (r8c == null || r8w == null) yield break;
            r1213ShotDir = R7Day10Mode.ArgValue("-r1213shots");
            if (string.IsNullOrEmpty(r1213ShotDir)) r1213ShotDir = Path.Combine(outDir, "shots");
            R1213CleanView();
            r8w.InspectResetAll();
            var shots = new List<object>();
            string[] fails = { };
            var failList = new List<string>();
            foreach (string spec in R1213Map)
            {
                string[] p = spec.Split('|');
                string req = p[0], rid = p[1], dir = p[2];
                bool flipped;
                int bi = R1213FindBuilding(rid, dir, out flipped);
                if (bi < 0) { failList.Add(req + " missing"); continue; }
                int origRot = r8c.snap.buildings[bi].rot;
                var b = r8c.snap.buildings[bi];
                Vector3 center = r8w.CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
                string prefix = "static/" + req + "_" + rid + "_" + dir + "_";
                r8w.InspectResetAll();
                R8TickAt(r8ViewTime);
                R8ApplyCamera(center, 2.6f);
                yield return R1213Shot(prefix + "normal.png");
                shots.Add(req + "|normal|" + rid);
                foreach (string st in p[3].Split(';'))
                {
                    r8w.InspectResetAll();
                    r8w.InspectApplyState(bi, st);
                    Dictionary<string, object> info = null;
                    for (int guard = 0; guard < 80; guard++)
                    {
                        R8TickAt(r8ViewTime);
                        info = r8w.InspectInfo(bi, r8ViewTime);
                        string res = info != null ? (info["resource"] as string ?? "") : "";
                        if (info != null && (info["state"] as string) == st && !(bool)info["fallback"]
                            && R1213ResourceOk(res, rid, st, dir)) break;
                        yield return null;
                    }
                    R8ApplyCamera(center, 2.6f);
                    R8TickAt(r8ViewTime);
                    yield return R1213Shot(prefix + st + ".png");
                    shots.Add(req + "|" + st + "|" + rid);
                }
                if (flipped) r8w.InspectSetDir(bi, (origRot & 1) == 0 ? "SE" : "SW");
            }
            r8w.InspectResetAll();
            yield return R1213TownWide("town/town_normal.png");
            foreach (var h in r8w.InspectHouses())
            {
                int bi = R1213Int(h, "index");
                r8w.InspectApplyState(bi, "open");
            }
            R8TickAt(r8ViewTime);
            yield return R1213TownWide("town/town_houses_open.png");
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r1213-shots-1", ["fixture"] = R7Day10Mode.FixtureName, ["shots"] = new List<object>(shots.ConvertAll(x => (object)x)),
                ["fails"] = new List<object>(failList.ConvertAll(x => (object)x)), ["pass"] = pass, ["fail"] = fail,
            };
            R6Write("r1213_shots.json", rep);
            Debug.Log("[R1213Shots] done shots=" + shots.Count + " fails=" + failList.Count);
            r8w.InspectResetAll();
        }

        IEnumerator RunR1213Dense()
        {
            yield return R1212Begin();
            if (r8c == null || r8w == null) yield break;
            r1213ShotDir = R7Day10Mode.ArgValue("-r1213shots");
            if (string.IsNullOrEmpty(r1213ShotDir)) r1213ShotDir = Path.Combine(outDir, "shots");
            R1213CleanView();
            r8w.InspectResetAll();
            var houses = r8w.InspectHouses();
            var byKeyDir = new Dictionary<string, int>();
            int n = 0;
            foreach (var h in houses)
            {
                int bi = R1213Int(h, "index");
                string key = R1213Str(h, "key"), dir = R1213Str(h, "dir");
                var b = r8c.snap.buildings[bi];
                Vector3 center = r8w.CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
                R8ApplyCamera(center, 1.8f);
                R8TickAt(r8ViewTime);
                yield return R1213Shot("dense/single_" + bi.ToString("00") + "_" + key + "_" + dir + ".png");
                if (R1213TargetHouse(key, dir)) { byKeyDir[key + "#" + dir] = bi; n++; }
            }
            Check("R1213 dense target house pairs present", byKeyDir.ContainsKey("r59_white_stone_cottage#SE") && byKeyDir.ContainsKey("r59_white_stone_cottage#SW")
                && byKeyDir.ContainsKey("r59_flower_vine_cabin#SE") && byKeyDir.ContainsKey("r59_flower_vine_cabin#SW")
                && byKeyDir.ContainsKey("r59_color_terrace#SE") && byKeyDir.ContainsKey("r59_color_terrace#SW"), "target=" + n);
            foreach (string key in new[] { "r59_white_stone_cottage", "r59_flower_vine_cabin", "r59_color_terrace" })
            {
                int a, b2;
                if (!byKeyDir.TryGetValue(key + "#SE", out a) || !byKeyDir.TryGetValue(key + "#SW", out b2)) continue;
                var x = r8c.snap.buildings[a]; var y = r8c.snap.buildings[b2];
                Vector3 cx = r8w.CellToWorld(x.x + x.w * 0.5f, x.y + x.h * 0.5f);
                Vector3 cy = r8w.CellToWorld(y.x + y.w * 0.5f, y.y + y.h * 0.5f);
                Vector3 mid = (cx + cy) * 0.5f;
                float half = Vector3.Distance(cx, cy) * 0.5f + 1.6f;
                R8ApplyCamera(mid, half);
                R8TickAt(r8ViewTime);
                yield return R1213Shot("dense/pair_" + key + "_SE_SW.png");
            }
            yield return R1213TownWide("dense/town_wide_normal.png");
            foreach (var h in houses) r8w.InspectApplyState(R1213Int(h, "index"), "open");
            R8TickAt(r8ViewTime);
            yield return R1213TownWide("dense/town_wide_houses_open.png");
            foreach (var h in houses) r8w.InspectApplyState(R1213Int(h, "index"), "empty");
            yield return new WaitForSecondsRealtime(0.12f);
            R8TickAt(r8ViewTime);
            yield return R1213TownWide("dense/town_wide_houses_empty.png");
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r1213-dense-1", ["fixture"] = R7Day10Mode.FixtureName, ["houses"] = houses.Count,
                ["target_instances"] = n, ["pass"] = pass, ["fail"] = fail,
            };
            R6Write("r1213_dense.json", rep);
            r8w.InspectResetAll();
            Debug.Log("[R1213Dense] done houses=" + houses.Count + " target=" + n);
        }

        IEnumerator RunR1213HousesScenario()
        {
            yield return R1212Begin();
            if (r8c == null || r8w == null) yield break;
            string shotArg = R7Day10Mode.ArgValue("-r1213shots");
            if (!string.IsNullOrEmpty(shotArg)) { r1213ShotHouses = true; r1213ShotDir = shotArg; R1213CleanView(); }
            var fails = new List<string>();
            var report = new Dictionary<string, object>
            {
                ["schema"] = "r1213-houses-1", ["fixture"] = R7Day10Mode.FixtureName,
                ["snapshot_buildings"] = r8c.snap.buildings.Count, ["houses"] = new Dictionary<string, object>(),
            };
            yield return R1213Houses(report, fails);
            report["art_counters_end"] = r8w.InspectArtCounters();
            report["fails"] = new List<object>(fails.ConvertAll(x => (object)x));
            report["pass"] = pass; report["fail"] = fail;
            R6Write("r1213_houses.json", report);
            Debug.Log("[R1213Houses] done pass=" + pass + " fail=" + fail + " fixture=" + R7Day10Mode.FixtureName);
        }

        IEnumerator RunR1213Day10()
        {
            yield return R1212Begin();
            if (r8c == null || r8w == null) yield break;
            r8w.collapseSeq.suppressSyncLoad = false;
            var fails = new List<string>();
            var report = new Dictionary<string, object>
            {
                ["schema"] = "r1213-day10-1", ["fixture"] = R7Day10Mode.FixtureName,
                ["snapshot_buildings"] = r8c.snap.buildings.Count,
                ["art_counters_start"] = r8w.InspectArtCounters(),
                ["matrix"] = new List<object>(),
                ["houses"] = new Dictionary<string, object>(),
                ["pottery_runtime"] = new Dictionary<string, object>(),
            };
            var rows = (List<object>)report["matrix"];
            // wait for initial damaged prefetch warm-up
            for (int i = 0; i < 120 && r8w.PrewarmPending > 0; i++) { r8w.PrewarmStep(); yield return null; }
            yield return R1213Matrix(rows, fails);
            yield return R1213Pottery(report, fails);
            bool hasRoadEntrance = false;
            if (r8c.sim != null && r8c.sim.L != null)
                foreach (var lh in r8c.sim.L.houses) if (lh.entranceFlat >= 0) { hasRoadEntrance = true; break; }
            if (hasRoadEntrance) yield return R1213Houses(report, fails);
            else report["houses"] = new Dictionary<string, object> { ["skipped"] = "fixture has no road entrance" };
            report["art_counters_end"] = r8w.InspectArtCounters();
            report["art01"] = r8w.Art01Report();
            report["fails"] = new List<object>(fails.ConvertAll(x => (object)x));
            report["pass"] = pass; report["fail"] = fail;
            R6Write("r1213_day10.json", report);
            Debug.Log("[R1213Day10] done pass=" + pass + " fail=" + fail + " fails=" + fails.Count + " fixture=" + R7Day10Mode.FixtureName);
        }
    }
}
