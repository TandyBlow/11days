using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Day10R7;
using UnityEngine;
using D10 = Day10;

namespace MobileUIR5
{
    // R12.1.4 runtime audit: full attackable enumeration, C batch mapping, pottery runtime, collapse groups and stills.
    public partial class R5ScenarioRunner
    {
        static readonly string[] R1214CKeys =
        {
            "r56_fish_shop_v0#SE", "r56_cafe_v0#SE", "r56_flower_shop_v0#SE", "coastal_restaurant#SE", "pottery_shop#SE",
        };
        static readonly string[] R1214WrongRids =
        {
            "r56_fish_shop_v1", "r56_fish_shop_v2", "r56_cafe_v1", "r56_cafe_v2", "r56_flower_shop_v1", "r56_flower_shop_v2",
        };

        static string R1214StaticName(string rid, string state, string dir)
        {
            return "d10_destroy_" + rid + "_" + state + "_" + dir + "_000.png";
        }

        int R1214FindSeq(string key)
        {
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
                if (r8w.HasSequenceArt(i) && r8w.SeqDirOf(i) == key) return i;
            return -1;
        }

        int R1214FindStaticRid(string rid, string dir)
        {
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                var b = r8c.snap.buildings[i];
                if (b.kind == D10.BuildingKind.Road) continue;
                if (r8w.buildingArt.ResolveRid(b.styleId, b.uid, b.baseId, b.rot) != rid) continue;
                if (R7BuildingArtLibrary.DirectionFor(b) == dir) return i;
            }
            return -1;
        }

        IEnumerator RunR1214C()
        {
            yield return R1212Begin();
            if (r8c == null || r8w == null) yield break;
            r8w.collapseSeq.suppressSyncLoad = false;
            for (int i = 0; i < 120 && r8w.PrewarmPending > 0; i++) { r8w.PrewarmStep(); yield return null; }
            var fails = new List<string>();
            var report = new Dictionary<string, object>
            {
                ["schema"] = "r1214-c-1", ["fixture"] = R7Day10Mode.FixtureName,
                ["snapshot_buildings"] = r8c.snap.buildings.Count,
                ["art_counters_start"] = r8w.InspectArtCounters(),
                ["matrix"] = new List<object>(), ["wrong_variants"] = new List<object>(),
                ["c_targets"] = new List<object>(), ["pottery_runtime"] = new Dictionary<string, object>(),
                ["c_collapse"] = new Dictionary<string, object>(),
            };
            var manifestKeys = new HashSet<string>();
            var libRep = r8w.collapseSeq.Report();
            var seqList = libRep.ContainsKey("sequences") ? libRep["sequences"] as List<object> : null;
            if (seqList != null) foreach (object o in seqList)
            {
                var d = o as Dictionary<string, object>;
                if (d != null && d.ContainsKey("key")) manifestKeys.Add(d["key"] as string ?? "");
            }
            report["manifest_sequence_dirs"] = manifestKeys.Count;
            int attackable = r8c.sim != null && r8c.sim.L != null && r8c.sim.L.attackable != null ? r8c.sim.L.attackable.Count : 0;
            report["attackable_count"] = attackable;

            var cPresent = new Dictionary<string, int>();
            foreach (string k in R1214CKeys) cPresent[k] = 0;
            var rows = (List<object>)report["matrix"];
            int missingDelta = 0, wrongAlias = 0, seqBound = 0, staticRows = 0, heartSkipped = 0;
            var seen = new HashSet<int>();
            if (r8c.sim != null && r8c.sim.L != null && r8c.sim.L.attackable != null)
            {
                foreach (int bi in r8c.sim.L.attackable)
                {
                    if (bi < 0 || bi >= r8c.snap.buildings.Count || !seen.Add(bi)) continue;
                    var b = r8c.snap.buildings[bi];
                    r8w.InspectResetAll();
                    R8TickAt(r8ViewTime);
                    var info0 = r8w.InspectInfo(bi, r8ViewTime);
                    if (info0 == null) { fails.Add("no info for attackable " + bi); continue; }
                    string rid = info0["rid"] as string ?? "";
                    string dir = info0["dir"] as string ?? "";
                    bool hasSeq = r8w.HasSequenceArt(bi);
                    string seqKey = hasSeq ? r8w.SeqDirOf(bi) : "";
                    string anim = info0.ContainsKey("animation") ? info0["animation"] as string ?? "" : "";
                    if (hasSeq) seqBound++;
                    if (hasSeq && !manifestKeys.Contains(seqKey)) { wrongAlias++; fails.Add("seq key not in manifest bi=" + bi + " " + seqKey); }
                    if (hasSeq && rid != "r53_courtyard_house" && !seqKey.StartsWith(rid + "#")) { wrongAlias++; fails.Add("wrong alias bi=" + bi + " rid=" + rid + " seq=" + seqKey); }
                    if (!hasSeq && !string.IsNullOrEmpty(anim)) { wrongAlias++; fails.Add("anim without seq bi=" + bi + " " + anim); }
                    if (cPresent.ContainsKey(seqKey)) cPresent[seqKey]++;
                    bool isC = arrayContains(R1214CKeys, seqKey);
                    if (isC && seqKey != rid + "#" + dir) { wrongAlias++; fails.Add("C mapping mismatch bi=" + bi + " " + rid + "#" + dir + " seq=" + seqKey); }
                    bool wrongVariant = arrayContains(R1214WrongRids, rid) || (Array.IndexOf(R1214CKeys, rid + "#SE") >= 0 && dir != "SE");
                    if (wrongVariant)
                    {
                        bool bound = hasSeq;
                        ((List<object>)report["wrong_variants"]).Add(new Dictionary<string, object>
                        {
                            ["building_index"] = bi, ["rid"] = rid, ["dir"] = dir, ["styleId"] = b.styleId, ["baseId"] = b.baseId,
                            ["rot"] = b.rot, ["isTrue"] = b.isTrue, ["hasSequence"] = bound, ["seqKey"] = seqKey,
                        });
                        if (bound) { wrongAlias++; fails.Add("wrong variant bound bi=" + bi + " " + rid + "#" + dir + " seq=" + seqKey); }
                    }
                    if (b.kind == D10.BuildingKind.OceanHeart)
                    {
                        heartSkipped++;
                        rows.Add(new Dictionary<string, object>
                        {
                            ["building_index"] = bi, ["uid"] = b.uid, ["rid"] = rid, ["dir"] = dir, ["style_id"] = b.styleId, ["base_id"] = b.baseId,
                            ["rot"] = b.rot, ["is_true"] = b.isTrue, ["kind"] = b.kind.ToString(), ["has_sequence"] = hasSeq,
                            ["seq_key"] = seqKey, ["animation"] = anim, ["heart_skipped"] = true, ["pass"] = true,
                        });
                        continue;
                    }
                    var row = new Dictionary<string, object>
                    {
                        ["building_index"] = bi, ["uid"] = b.uid, ["rid"] = rid, ["dir"] = dir, ["style_id"] = b.styleId, ["base_id"] = b.baseId,
                        ["rot"] = b.rot, ["is_true"] = b.isTrue, ["kind"] = b.kind.ToString(), ["has_sequence"] = hasSeq,
                        ["seq_key"] = seqKey, ["seq_variant"] = info0["seqVariant"] as string ?? "", ["animation"] = anim,
                        ["states"] = new List<object>(),
                    };
                    bool rowOk = true;
                    var stList = (List<object>)row["states"];
                    foreach (string st in new[] { "damaged", "critical", "ruin" })
                    {
                        r8w.InspectResetAll();
                        R8TickAt(r8ViewTime);
                        int m0 = r8w.MissingDamageCount, r0 = r8w.MissingRuinCount, f0 = r8w.FallbackRuinCount, a0 = r8w.buildingArt.MissingCount;
                        var info = r8w.InspectInfo(bi, r8ViewTime);
                        bool applied = false; int ticks = 0;
                        if (st == "ruin" && hasSeq)
                        {
                            applied = r8w.InspectApplyState(bi, st);
                            for (int g = 0; g < 30; g++)
                            {
                                ticks = g + 1; R8TickAt(r8ViewTime); info = r8w.InspectInfo(bi, r8ViewTime);
                                if (applied && info != null && Convert.ToInt32(info["frame"]) == Convert.ToInt32(info["lastFrame"]) && !(bool)info["fallback"]) break;
                                yield return null;
                            }
                        }
                        else if (st == "ruin")
                        {
                            applied = r8w.InspectApplyState(bi, st);
                            for (int g = 0; g < 60; g++)
                            {
                                ticks = g + 1; R8TickAt(r8ViewTime); info = r8w.InspectInfo(bi, r8ViewTime);
                                string res = info != null ? (info["resource"] as string ?? "") : "";
                                if (applied && info != null && (info["state"] as string) == st && !(bool)info["fallback"]
                                    && res.Replace('\\', '/').EndsWith(R1214StaticName(rid, st, dir))) break;
                                yield return null;
                            }
                        }
                        else
                        {
                            for (int g = 0; g < 60; g++)
                            {
                                if (g == 0) applied = r8w.InspectApplyState(bi, st);
                                ticks = g + 1; R8TickAt(r8ViewTime); info = r8w.InspectInfo(bi, r8ViewTime);
                                string res = info != null ? (info["resource"] as string ?? "") : "";
                                if (applied && info != null && (info["state"] as string) == st && !(bool)info["fallback"]
                                    && res.Replace('\\', '/').EndsWith(R1214StaticName(rid, st, dir))) break;
                                yield return null;
                            }
                        }
                        string resource = info != null ? (info["resource"] as string ?? "") : "";
                        bool resolved;
                        if (st == "ruin" && hasSeq)
                        {
                            string expDir = (seqKey ?? "").Replace('#', '_');
                            resolved = applied && info != null && Convert.ToInt32(info["frame"]) == Convert.ToInt32(info["lastFrame"])
                                && (info["state"] as string) == "ruin" && !(bool)info["fallback"]
                                && resource.Replace('\\', '/').Contains("/Art03/" + expDir + "/");
                        }
                        else
                        {
                            resolved = applied && info != null && (info["state"] as string) == st && !(bool)info["fallback"]
                                && resource.Replace('\\', '/').EndsWith(R1214StaticName(rid, st, dir));
                        }
                        int dm = r8w.MissingDamageCount - m0, dr = r8w.MissingRuinCount - r0, df = r8w.FallbackRuinCount - f0, da = r8w.buildingArt.MissingCount - a0;
                        bool countersOk = dm == 0 && dr == 0 && df == 0 && da == 0;
                        bool ok = resolved && countersOk;
                        if (!ok) { rowOk = false; fails.Add("bi=" + bi + " " + rid + "#" + dir + "#" + st + " resolved=" + resolved + " counters=" + dm + "/" + dr + "/" + df + "/" + da + " res=" + resource); }
                        else staticRows++;
                        stList.Add(new Dictionary<string, object>
                        {
                            ["state"] = st, ["pass"] = ok, ["resolved"] = resolved, ["applied"] = applied, ["ticks"] = ticks,
                            ["resource"] = resource, ["expected_file"] = st == "ruin" && hasSeq ? seqKey : R1214StaticName(rid, st, dir),
                            ["frame"] = info != null ? info["frame"] : null, ["last_frame"] = info != null ? info["lastFrame"] : null,
                            ["fallback"] = info != null && (bool)info["fallback"],
                            ["counter_delta"] = new Dictionary<string, object> { ["missing_damage"] = dm, ["missing_ruin"] = dr, ["fallback_ruin"] = df, ["art01_missing"] = da },
                        });
                    }
                    row["pass"] = rowOk;
                    rows.Add(row);
                }
            }
            foreach (string k in R1214CKeys)
                ((List<object>)report["c_targets"]).Add(new Dictionary<string, object> { ["key"] = k, ["building_count"] = cPresent[k] });
            report["attackable_enumerated"] = rows.Count;
            report["sequence_bound"] = seqBound;
            report["state_checks"] = staticRows;
            report["heart_skipped"] = heartSkipped;
            report["wrong_alias_count"] = wrongAlias;
            Check("R1214 dynamic enumeration covers attackable buildings", rows.Count > 0 && seqBound > 0, "rows=" + rows.Count + " seq=" + seqBound);
            int cMissing = 0;
            foreach (string k in R1214CKeys) if (cPresent[k] <= 0) cMissing++;
            Check("R1214 C batch targets present", cMissing == 0, "missing=" + cMissing + " counts=" + cPresent["r56_fish_shop_v0#SE"] + "/" + cPresent["r56_cafe_v0#SE"] + "/" + cPresent["r56_flower_shop_v0#SE"] + "/" + cPresent["coastal_restaurant#SE"] + "/" + cPresent["pottery_shop#SE"]);
            Check("R1214 dynamic matrix zero missing/fallback/wrong alias", fails.Count == 0 && wrongAlias == 0, "fails=" + fails.Count + " wrongAlias=" + wrongAlias + " first=" + (fails.Count > 0 ? fails[0] : ""));

            // pottery runtime continuity (same t=0/0.1667/2.8834/3.2 samples as R12.1.3)
            int pbi = R1214FindSeq("pottery_shop#SE");
            if (pbi < 0) { fails.Add("pottery building missing"); Check("R1214 pottery runtime building", false, "missing"); }
            else
            {
                r8w.InspectResetAll();
                double t0 = 5000.0;
                bool started = r8w.InspectCollapse(pbi, false, t0);
                var steps = new List<object>();
                Func<double, int, Dictionary<string, object>> sample = (dt, expectedFrame) =>
                {
                    R8TickAt(t0 + dt);
                    var info = r8w.InspectInfo(pbi, t0 + dt);
                    string res = info != null ? (info["resource"] as string ?? "") : "";
                    bool ok = info != null && Convert.ToInt32(info["frame"]) == expectedFrame && Convert.ToInt32(info["lastFrame"]) == 32 && !(bool)info["fallback"];
                    steps.Add(new Dictionary<string, object>
                    {
                        ["dt"] = dt, ["expected_frame"] = expectedFrame, ["frame"] = info != null ? info["frame"] : null,
                        ["resource"] = res, ["collapse_state"] = info != null ? info["collapseState"] : null,
                        ["overlay_active"] = info != null && (bool)info["overlayActive"], ["originals_hidden"] = info != null && (bool)info["originalsHidden"],
                        ["fallback"] = info != null && (bool)info["fallback"], ["pass"] = ok,
                    });
                    return info;
                };
                sample(0.0, 0); sample(0.1667, 1); sample(2.8834, 32);
                var hold = sample(3.2, 32);
                string res0 = ((steps[0] as Dictionary<string, object>)["resource"] as string ?? "").Replace('\\', '/');
                string res1 = ((steps[1] as Dictionary<string, object>)["resource"] as string ?? "").Replace('\\', '/');
                string resEnd = ((steps[2] as Dictionary<string, object>)["resource"] as string ?? "").Replace('\\', '/');
                bool okAll = started && res0.EndsWith("pottery_shop_SE/0001.png") && res1.EndsWith("pottery_shop_SE/0011.png")
                    && resEnd.EndsWith("pottery_shop_SE/0174.png") && hold != null && Convert.ToInt32(hold["frame"]) == 32
                    && Convert.ToInt32(hold["collapseState"]) == 2 && (bool)hold["overlayActive"] && (bool)hold["originalsHidden"];
                if (!okAll) fails.Add("pottery runtime continuity " + res0 + " / " + res1 + " / " + resEnd);
                report["pottery_runtime"] = new Dictionary<string, object>
                {
                    ["building_index"] = pbi, ["started"] = started, ["steps"] = steps,
                    ["final_frame"] = hold != null ? hold["frame"] : null, ["final_state"] = hold != null ? hold["state"] : null,
                    ["duration"] = hold != null ? hold["duration"] : null,
                };
                Check("R1214 pottery runtime first/second/final continuity", okAll, res0 + " | " + res1 + " | " + resEnd);
            }

            // simultaneous C batch collapse (includes pottery + 4 new C shops)
            r8w.InspectResetAll();
            R8TickAt(r8ViewTime);
            var cbis = new List<int>();
            var ckeys = new List<string>();
            foreach (string k in R1214CKeys)
            {
                int bi = R1214FindSeq(k);
                if (bi >= 0) { cbis.Add(bi); ckeys.Add(k); }
            }
            var cCol = new Dictionary<string, object>
            {
                ["targets"] = cbis.Count, ["keys"] = new List<object>(ckeys.ConvertAll(x => (object)x)),
                ["counters_before"] = r8w.InspectArtCounters(), ["rows"] = new List<object>(),
            };
            if (cbis.Count > 0)
            {
                double t0 = r8ViewTime;
                foreach (int bi in cbis) R8Inject(bi, t0);
                R8TickAt(t0);
                float end = Time.unscaledTime + 3.45f;
                while (Time.unscaledTime < end) { R8Step(Time.unscaledDeltaTime); yield return null; }
                string det; bool doneAll = R1212AllDone(cbis, out det);
                var crow = (List<object>)cCol["rows"];
                foreach (int bi in cbis)
                {
                    var info = r8w.InspectInfo(bi, r8ViewTime);
                    crow.Add(new Dictionary<string, object>
                    {
                        ["building_index"] = bi, ["key"] = r8w.SeqDirOf(bi), ["rid"] = info != null ? info["rid"] : null,
                        ["dir"] = info != null ? info["dir"] : null, ["frame"] = info != null ? info["frame"] : null,
                        ["last_frame"] = info != null ? info["lastFrame"] : null, ["state"] = info != null ? info["state"] : null,
                        ["collapse_state"] = info != null ? info["collapseState"] : null,
                        ["fallback"] = info != null && (bool)info["fallback"],
                        ["overlay_active"] = info != null && (bool)info["overlayActive"],
                        ["originals_hidden"] = info != null && (bool)info["originalsHidden"],
                    });
                }
                cCol["done"] = doneAll; cCol["detail"] = det;
                cCol["counters_after"] = r8w.InspectArtCounters();
                report["c_collapse"] = cCol;
                Check("R1214 C batch simultaneous collapse done", doneAll && cbis.Count == R1214CKeys.Length, "targets=" + cbis.Count + " " + det);
            }
            else report["c_collapse"] = cCol;
            report["art_counters_end"] = r8w.InspectArtCounters();
            report["fails"] = new List<object>(fails.ConvertAll(x => (object)x));
            report["pass"] = pass; report["fail"] = fail;
            R6Write("r1214_c.json", report);
            Debug.Log("[R1214C] done pass=" + pass + " fail=" + fail + " rows=" + rows.Count + " seq=" + seqBound);
            r8w.InspectResetAll();
        }

        static bool arrayContains(string[] arr, string v)
        {
            if (arr == null || v == null) return false;
            for (int i = 0; i < arr.Length; i++) if (arr[i] == v) return true;
            return false;
        }

        IEnumerator RunR1214Shots()
        {
            yield return R1212Begin();
            if (r8c == null || r8w == null) yield break;
            r8w.collapseSeq.suppressSyncLoad = false;
            r1213ShotDir = R7Day10Mode.ArgValue("-r1214shotdir");
            if (string.IsNullOrEmpty(r1213ShotDir)) r1213ShotDir = Path.Combine(outDir, "shots");
            R1213CleanView();
            r8w.InspectResetAll();
            string mode = R7Day10Mode.ArgValue("-r1214mode") ?? "town";
            var report = new Dictionary<string, object>
            {
                ["schema"] = "r1214-shots-1", ["fixture"] = R7Day10Mode.FixtureName, ["mode"] = mode,
                ["shots"] = new List<object>(), ["groups"] = new List<object>(), ["fails"] = new List<object>(),
            };
            var shots = (List<object>)report["shots"];
            var fails = new List<string>();
            if (mode == "town")
            {
                yield return R1213TownWide("town/town_wide_normal.png");
                shots.Add("town/town_wide_normal.png");
            }
            else if (mode == "fourstates" || mode == "true")
            {
                var keys = new List<string>();
                if (mode == "fourstates")
                {
                    string ks = R7Day10Mode.ArgValue("-r1214keys");
                    if (string.IsNullOrEmpty(ks)) ks = string.Join(",", R1214CKeys);
                    foreach (string k in ks.Split(',')) if (k.Trim().Length > 0) keys.Add(k.Trim());
                }
                else
                {
                    for (int i = 0; i < r8c.snap.buildings.Count; i++)
                    {
                        var info = r8w.InspectInfo(i, r8ViewTime);
                        if (info != null && (bool)info["isTrue"])
                        {
                            keys.Add(r8w.HasSequenceArt(i) ? "SEQ:" + i : "BI:" + i);
                            if (keys.Count >= 4) break;
                        }
                    }
                }
                foreach (string key in keys)
                {
                    int bi;
                    if (key.StartsWith("SEQ:", StringComparison.Ordinal)) int.TryParse(key.Substring(4), out bi);
                    else if (key.StartsWith("BI:", StringComparison.Ordinal)) int.TryParse(key.Substring(3), out bi);
                    else bi = R1214FindSeq(key);
                    if (bi < 0) { fails.Add("key not found " + key); continue; }
                    var info0 = r8w.InspectInfo(bi, r8ViewTime);
                    string label = (info0 != null ? ((info0["rid"] as string ?? "unknown") + "_" + (info0["dir"] as string ?? "")) : "b" + bi) + "_b" + bi;
                    string prefix = mode + "/" + label + "_";
                    var b = r8c.snap.buildings[bi];
                    Vector3 center = r8w.CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
                    r8w.InspectResetAll(); R8TickAt(r8ViewTime); R8ApplyCamera(center, 2.6f);
                    yield return R1213Shot(prefix + "normal.png"); shots.Add(prefix + "normal.png");
                    foreach (string st in new[] { "damaged", "critical", "ruin" })
                    {
                        r8w.InspectResetAll();
                        bool applied = r8w.InspectApplyState(bi, st);
                        Dictionary<string, object> info = null;
                        for (int g = 0; g < 60; g++)
                        {
                            R8TickAt(r8ViewTime);
                            info = r8w.InspectInfo(bi, r8ViewTime);
                            if (applied && info != null && (info["state"] as string) == st && !(bool)info["fallback"]) break;
                            yield return null;
                        }
                        R8ApplyCamera(center, 2.6f); R8TickAt(r8ViewTime);
                        yield return R1213Shot(prefix + st + ".png"); shots.Add(prefix + st + ".png");
                        if (!(applied && info != null && (info["state"] as string) == st && !(bool)info["fallback"]))
                            fails.Add(label + "#" + st + " not resolved");
                    }
                }
            }
            else if (mode == "group")
            {
                string ks = R7Day10Mode.ArgValue("-r1214keys") ?? "";
                string gname = R7Day10Mode.ArgValue("-r1214groupname") ?? "group";
                var targets = new List<int>();
                var usedKeys = new List<object>();
                foreach (string raw in ks.Split(','))
                {
                    string k = raw.Trim();
                    if (k.Length == 0) continue;
                    int bi = R1214FindSeq(k);
                    if (bi < 0) { fails.Add("group key not found " + k); continue; }
                    if (!targets.Contains(bi)) { targets.Add(bi); usedKeys.Add(r8w.SeqDirOf(bi)); }
                }
                var g = new Dictionary<string, object> { ["name"] = gname, ["targets"] = targets.Count, ["keys"] = usedKeys, ["shots"] = new List<object>() };
                if (targets.Count > 0)
                {
                    R1212Reset();
                    Vector3 center; float ortho = R8Frame(targets, 1.0f, -0.4f, 1.8f, 1.25f, out center);
                    yield return R8FrameCamera(center, ortho);
                    yield return R8RunFor(0.6f);
                    double t0 = r8ViewTime;
                    Vector3 cw0; float frameOrtho = R8Frame(targets, 1.0f, -0.4f, 1.8f, 1.25f, out cw0);
                    R8ApplyCamera(cw0, frameOrtho);
                    foreach (int bi in targets) R8Inject(bi, t0);
                    R8TickAt(t0);
                    var gs = (List<object>)g["shots"];
                    foreach (var at in new[] { new KeyValuePair<string, double>("0_1667", 0.1667), new KeyValuePair<string, double>("0_800", 0.8), new KeyValuePair<string, double>("3_050", 3.05) })
                    {
                        double target = t0 + at.Value;
                        if (r8ViewTime < target - 0.02) yield return R8RunUntil(target - 0.02);
                        R8TickAt(target);
                        string f = gname + "_" + at.Key + ".png";
                        yield return R1213Shot("group/" + f);
                        gs.Add(new Dictionary<string, object> { ["file"] = f, ["elapsed"] = at.Value, ["frames"] = new List<object>(targets.ConvertAll(x => (object)r8w.CollapseFrameOf(x))) });
                    }
                    string det; bool done = R1212AllDone(targets, out det);
                    g["done"] = done; g["detail"] = det;
                    g["rows"] = new List<object>();
                    foreach (int bi in targets)
                    {
                        var info = r8w.InspectInfo(bi, r8ViewTime);
                        ((List<object>)g["rows"]).Add(new Dictionary<string, object>
                        {
                            ["building_index"] = bi, ["key"] = r8w.SeqDirOf(bi), ["frame"] = info != null ? info["frame"] : null,
                            ["last_frame"] = info != null ? info["lastFrame"] : null, ["fallback"] = info != null && (bool)info["fallback"],
                            ["overlay_active"] = info != null && (bool)info["overlayActive"], ["originals_hidden"] = info != null && (bool)info["originalsHidden"],
                        });
                    }
                    if (!done) fails.Add(gname + " collapse not done: " + det);
                    Check("R1214 group " + gname + " collapse done", done, "targets=" + targets.Count + " " + det);
                }
                ((List<object>)report["groups"]).Add(g);
            }
            report["fails"] = new List<object>(fails.ConvertAll(x => (object)x));
            report["pass"] = pass; report["fail"] = fail;
            R6Write("r1214_shots.json", report);
            Debug.Log("[R1214Shots] done mode=" + mode + " shots=" + shots.Count + " fails=" + fails.Count);
            r8w.InspectResetAll();
        }
    }
}
