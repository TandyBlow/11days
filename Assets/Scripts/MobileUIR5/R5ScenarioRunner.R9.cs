using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Day10R7;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using D10 = Day10;

namespace MobileUIR5
{
    // R9: courtyard-house 3D collapse, dense street, lighting A/B and perf checks (-r7_r9 -r9mode house|street|light|perf).
    public partial class R5ScenarioRunner
    {
        static int R9I(string key, int def)
        {
            string v = R7Day10Mode.ArgValue(key);
            int n;
            if (!string.IsNullOrEmpty(v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            return def;
        }

        int R9FindHouse(string seqDir, List<int> skip)
        {
            string want = "r53_courtyard_house#" + seqDir;
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                D10.SnapshotBuilding b = r8c.snap.buildings[i];
                if (b.kind != D10.BuildingKind.Residence || b.baseId != "courtyard_house") continue;
                if (skip != null && skip.Contains(i)) continue;
                if (!r8w.HasSequenceArt(i)) continue;
                if (r8w.SeqDirOf(i) == want) return i;
            }
            return -1;
        }

        List<int> R9HousesByDistance(float cx, float cy)
        {
            var list = new List<int>();
            var dist = new Dictionary<int, float>();
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                D10.SnapshotBuilding b = r8c.snap.buildings[i];
                if (b.kind != D10.BuildingKind.Residence || b.baseId != "courtyard_house" || !r8w.HasSequenceArt(i)) continue;
                float dx = b.x + b.w * 0.5f - cx, dy = b.y + b.h * 0.5f - cy;
                dist[i] = dx * dx + dy * dy;
                list.Add(i);
            }
            list.Sort((a, b) => dist[a].CompareTo(dist[b]));
            return list;
        }

        int R9NearestShop(float cx, float cy, bool wantSeq, List<int> skip)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                D10.SnapshotBuilding b = r8c.snap.buildings[i];
                if (b.kind != D10.BuildingKind.Shop) continue;
                if (skip != null && skip.Contains(i)) continue;
                if (wantSeq != r8w.HasSequenceArt(i)) continue;
                float dx = b.x + b.w * 0.5f - cx, dy = b.y + b.h * 0.5f - cy;
                float d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        Vector3 R9HouseCenter(int bi)
        {
            D10.SnapshotBuilding b = r8c.snap.buildings[bi];
            return r8w.CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f) + new Vector3(0f, 0.40f, 0f);
        }

        IEnumerator R9ShotHouse(string label, int bi, string tag, bool first, List<object> rows, List<object> targets)
        {
            D10.SnapshotBuilding b = r8c.snap.buildings[bi];
            yield return R8FrameCamera(R9HouseCenter(bi), R8F("-r9ortho", 1.52f));
            yield return R8RunFor(0.9f);
            string dbg0 = r8w.CollapseDebug(bi);
            string dirKey = r8w.SeqDirOf(bi);
            string variant = r8w.SeqVariantOf(bi);
            float glowBefore = r8w.GlowAlphaOf(bi);
            Check("r9 house " + label + " bound to art03 seq", dbg0.Contains("seq=yes") && r8w.CollapseState(bi) == 0, dbg0 + " @" + b.x + "," + b.y + " seq=" + dirKey);
            R8TickAt(r8ViewTime);
            yield return R7Shot(r8c, tag + "_1_intact.png");
            // real battles always land hits before destruction; emulate the pre-hit so frames prefetch async
            int syncBefore = r8w.collapseSeq.SyncFallbacks;
            r8w.HandleEvent(new Dictionary<string, object> { ["type"] = "building_hit", ["building"] = bi, ["t"] = r8ViewTime, ["attackerUid"] = 0 });
            yield return R8RunFor(0.5f);
            double t0 = r8ViewTime;
            R8Inject(bi, t0);
            Check("r9 house " + label + " collapse window 2.9s", r8w.RemainingCollapseSeconds(t0) > 2.75f, "rem=" + r8w.RemainingCollapseSeconds(t0).ToString("0.###", CultureInfo.InvariantCulture));
            R8TickAt(t0);
            var entry = new Dictionary<string, object>
            {
                ["label"] = label, ["building"] = bi, ["uid"] = b.uid, ["x"] = b.x, ["y"] = b.y, ["seq"] = dirKey, ["variant"] = variant,
                ["t0"] = Math.Round(t0, 3), ["glow_before"] = Math.Round(glowBefore, 3), ["shots"] = rows,
            };
            string[] files = { "2_first", "3_early", "4_drop", "5_mid", "6_late" };
            double[] at = { 0.05, 0.3333, 0.8, 1.2333, 2.0 };
            for (int k = 0; k < files.Length; k++)
            {
                yield return R8ShotsAt(t0, at[k], tag + "_" + files[k] + ".png");
                rows.Add(new Dictionary<string, object>
                {
                    ["file"] = tag + "_" + files[k] + ".png", ["requested_elapsed"] = at[k], ["elapsed"] = Math.Round(r8ViewTime - t0, 4),
                    ["state"] = r8w.CollapseState(bi), ["frame"] = r8w.CollapseFrameOf(bi), ["identity"] = r8w.CollapseOverlayIsIdentity(bi), ["debug"] = r8w.CollapseDebug(bi),
                });
            }
            float guard = Time.unscaledTime + 4.5f;
            while (r8w.CollapseState(bi) != 2 && Time.unscaledTime < guard) { R8Step(Time.unscaledDeltaTime); yield return null; }
            double doneEl = r8ViewTime - t0;
            yield return R8RunFor(0.45f);
            R8TickAt(r8ViewTime);
            yield return R7Shot(r8c, tag + "_7_ruin.png");
            float glowAfter = r8w.GlowAlphaOf(bi);
            int res = r8w.ResidualCountOf(bi);
            entry["done_elapsed"] = Math.Round(doneEl, 3);
            entry["ruin_frame"] = r8w.CollapseFrameOf(bi);
            entry["ruin_debug"] = r8w.CollapseDebug(bi);
            entry["glow_after"] = Math.Round(glowAfter, 3);
            entry["residual_sprites"] = res;
            entry["loaded_after"] = r8w.collapseSeq.LoadedTextures;
            if (targets != null) targets.Add(entry);
            rows.Add(new Dictionary<string, object> { ["file"] = tag + "_7_ruin.png", ["elapsed"] = Math.Round(r8ViewTime - t0, 3), ["state"] = r8w.CollapseState(bi), ["frame"] = r8w.CollapseFrameOf(bi), ["glow"] = Math.Round(glowAfter, 4), ["residual"] = res });
            Check("r9 house " + label + " completes into permanent ruin", r8w.CollapseState(bi) == 2 && r8w.CollapseFrameOf(bi) == 32 && r8w.CollapseOverlayIsIdentity(bi), entry["ruin_debug"] as string);
            Check("r9 house " + label + " done near 2.9s", doneEl >= 2.9 && doneEl <= 3.2, "done=" + doneEl.ToString("0.###", CultureInfo.InvariantCulture));
            Check("r9 house " + label + " window light fades out", glowBefore > 0.05f && glowAfter <= 0.001f, "before=" + glowBefore.ToString("0.###", CultureInfo.InvariantCulture) + " after=" + glowAfter.ToString("0.###", CultureInfo.InvariantCulture));
            Check("r9 house " + label + " persistent residuals", res >= 10, "sprites=" + res);
            Check("r9 house " + label + " collapse frames all async", r8w.collapseSeq.SyncFallbacks == syncBefore, "sync_delta=" + (r8w.collapseSeq.SyncFallbacks - syncBefore) + " async=" + r8w.collapseSeq.AsyncDecodes);
            yield return R8RunFor(0.3f);
        }

        IEnumerator R9HouseMode()
        {
            var report = new Dictionary<string, object> { ["mode"] = "house", ["fixture"] = R7Day10Mode.FixtureName, ["targets"] = new List<object>() };
            var list = (List<object>)report["targets"];
            var used = new List<int>();
            int preset = R9BattleLighting.ResolvePreset();
            // Daytime close-up (preview look) on an intact house.
            int dayBi = R9FindHouse("SE_B", null);
            if (dayBi < 0) dayBi = R9FindHouse("SE", null);
            if (dayBi >= 0)
            {
                used.Add(dayBi);
                r8w.ApplyDayPreviewLook();
                yield return R8RunFor(0.25f);
                yield return R8FrameCamera(R9HouseCenter(dayBi), R8F("-r9ortho", 1.52f));
                yield return R8RunFor(0.9f);
                R8TickAt(r8ViewTime);
                yield return R7Shot(r8c, "r9_house_day_1_intact.png");
                double t0 = r8ViewTime;
                R8Inject(dayBi, t0);
                yield return R8ShotsAt(t0, 1.2333, "r9_house_day_2_collapse.png");
                float g = Time.unscaledTime + 4.5f;
                while (r8w.CollapseState(dayBi) != 2 && Time.unscaledTime < g) { R8Step(Time.unscaledDeltaTime); yield return null; }
                yield return R8RunFor(0.45f);
                R8TickAt(r8ViewTime);
                yield return R7Shot(r8c, "r9_house_day_3_ruin.png");
                report["day_target"] = dayBi;
                Check("r9 house day preview collapse done", r8w.CollapseState(dayBi) == 2, r8w.CollapseDebug(dayBi));
            }
            // Night look for the night close-ups and collapse sequences.
            r8w.ApplyR9BattleLightingNow(preset);
            yield return R8RunFor(0.3f);
            string[] keys = { "SE", "SE_B", "SW", "SW_B" };
            for (int ki = 0; ki < keys.Length; ki++)
            {
                int bi = R9FindHouse(keys[ki], used);
                if (bi < 0) continue;
                used.Add(bi);
                var entry = new Dictionary<string, object> { ["label"] = keys[ki], ["shots"] = new List<object>() };
                yield return R9ShotHouse(keys[ki], bi, "r9_house_" + keys[ki], true, (List<object>)entry["shots"], list);
                // move away between targets
                yield return R8RunFor(0.2f);
            }
            Check("r9 house SE variant A present", R9FindHouse("SE", null) >= 0);
            Check("r9 house SE variant B present", R9FindHouse("SE_B", null) >= 0);
            report["art03"] = r8w.collapseSeq.Report();
            report["art03_report"] = r8w.CollapseReport();
            report["lighting"] = r8w.BattleLightingReport();
            report["loaded_after"] = r8w.collapseSeq.LoadedTextures;
            report["residual_sprites"] = r8w.ResidualCount;
            report["elapsed_seconds"] = Math.Round(Time.unscaledTime - r8PerfT0, 1);
            R6Write("r9_house.json", report);
        }

        IEnumerator R9WalkTo(double target, float guardReal = 20f)
        {
            float guard = Time.unscaledTime + guardReal;
            float lastT = Time.unscaledTime;
            while (r8ViewTime < target && Time.unscaledTime < guard)
            {
                float now = Time.unscaledTime;
                float dt = Mathf.Min(0.1f, now - lastT);
                lastT = now;
                int ticks = Mathf.Max(1, Mathf.RoundToInt(dt * 60f * r8Speed));
                for (int i = 0; i < ticks && r8ViewTime < target; i++)
                {
                    if (r8c.sim.ended) break;
                    r8c.sim.AdvanceOneTick();
                    double vt = r8c.sim.now;
                    r8ViewTime = vt;
                    r8w.Tick(vt, vt, true, r8Speed, r8c.eventsSeen);
                }
                if (r8c.hud != null) r8c.hud.Tick();
                yield return null;
            }
        }

        IEnumerator R9StreetMode()
        {
            var report = new Dictionary<string, object> { ["mode"] = "street", ["fixture"] = R7Day10Mode.FixtureName, ["note"] = "frozen-view test scene: scripted building_destroyed events on real dense layout; resident motion from live sim ticks" };
            int spawned = 0, damage = 0;
            r8c.AdvanceSimForOpening(10.5, out spawned, out damage);
            r8ViewTime = r8c.sim.now;
            R8TickAt(r8ViewTime);
            report["prewarm"] = new Dictionary<string, object> { ["spawned"] = spawned, ["damage"] = damage, ["sim"] = Math.Round(r8ViewTime, 2), ["residents"] = r8w.ActiveResidentViews };
            Check("r9 street residents spawned on roads", r8w.ActiveResidentViews > 20, "res=" + r8w.ActiveResidentViews + " spawned=" + spawned);
            r8w.ApplyR9BattleLightingNow(R9BattleLighting.ResolvePreset());
            yield return R8RunFor(0.3f);

            var houses = R9HousesByDistance(54f, 42f);
            Check("r9 street dense courtyard cluster found", houses.Count >= 5, "houses=" + houses.Count);
            if (houses.Count < 5) yield break;
            var skip = new List<int>();
            int h1 = houses[0], h2 = houses[1], h3 = houses[2], h4 = houses[3], h5 = houses[4];
            int shop1 = R9NearestShop(50f, 50f, false, null);
            int shop2 = R9NearestShop(50f, 50f, true, null);
            if (shop2 < 0) shop2 = R9NearestShop(50f, 50f, false, new List<int> { shop1 });
            var frameBis = new List<int> { h1, h2, h3, h4, h5 };
            if (shop1 >= 0) frameBis.Add(shop1);
            if (shop2 >= 0) frameBis.Add(shop2);
            Vector3 center;
            float ortho = R8Frame(frameBis, 1.20f, -0.25f, 1.85f, 1.14f, out center);
            yield return R8FrameCamera(center, ortho);
            yield return R8RunFor(0.8f);
            R8TickAt(r8ViewTime);
            yield return R7Shot(r8c, "r9_street_1_intact.png");
            double t0 = r8ViewTime;
            var ev = new Dictionary<string, object>
            {
                ["mode"] = "street", ["fixture"] = R7Day10Mode.FixtureName, ["ortho"] = Math.Round(ortho, 3), ["t0"] = Math.Round(t0, 3),
                ["houses"] = new List<object> { h1, h2, h3, h4, h5 }, ["shop_legacy"] = shop1, ["shop_seq"] = shop2, ["events"] = new List<object>(),
            };
            var evs = (List<object>)ev["events"];
            evs.Add(new Dictionary<string, object> { ["at"] = 0.0, ["kind"] = "house", ["bi"] = h1, ["seq"] = r8w.SeqDirOf(h1) });
            evs.Add(new Dictionary<string, object> { ["at"] = 1.3, ["kind"] = "house_adjacent", ["bi"] = h2, ["seq"] = r8w.SeqDirOf(h2) });
            evs.Add(new Dictionary<string, object> { ["at"] = 2.7, ["kind"] = "two_same_model", ["bi"] = new List<object> { h3, h4 }, ["seq"] = new List<object> { r8w.SeqDirOf(h3), r8w.SeqDirOf(h4) } });
            if (shop1 >= 0) evs.Add(new Dictionary<string, object> { ["at"] = 4.6, ["kind"] = "mixed_house_shop", ["house"] = h5, ["shop"] = shop1 });
            if (shop2 >= 0) evs.Add(new Dictionary<string, object> { ["at"] = 5.5, ["kind"] = "shop_seq", ["bi"] = shop2, ["seq"] = r8w.SeqDirOf(shop2) });

            R8Inject(h1, t0);
            yield return R9WalkTo(t0 + 0.9);
            yield return R7Shot(r8c, "r9_street_2_h1_mid.png");
            yield return R9WalkTo(t0 + 1.3);
            R8Inject(h2, r8ViewTime);
            yield return R9WalkTo(t0 + 2.2);
            yield return R7Shot(r8c, "r9_street_3_h2_mid.png");
            yield return R9WalkTo(t0 + 2.7);
            R8Inject(h3, r8ViewTime); R8Inject(h4, r8ViewTime);
            yield return R9WalkTo(t0 + 3.6);
            yield return R7Shot(r8c, "r9_street_4_two_same_model_mid.png");
            yield return R9WalkTo(t0 + 4.6);
            R8Inject(h5, r8ViewTime);
            if (shop1 >= 0) R8Inject(shop1, r8ViewTime);
            yield return R9WalkTo(t0 + 5.45);
            yield return R7Shot(r8c, "r9_street_5_mixed_mid.png");
            if (shop2 >= 0)
            {
                yield return R9WalkTo(t0 + 5.6);
                R8Inject(shop2, r8ViewTime);
                yield return R9WalkTo(t0 + 6.2);
                yield return R7Shot(r8c, "r9_street_6_shop_mid.png");
            }
            yield return R9WalkTo(t0 + 8.4);
            yield return R7Shot(r8c, "r9_street_7_ruin.png");
            int res1 = r8w.ResidualCount;
            int hDone1 = r8w.CollapseState(h1), h2Done = r8w.CollapseState(h2), h3Done = r8w.CollapseState(h3), h4Done = r8w.CollapseState(h4);
            float glow1 = r8w.GlowAlphaOf(h1);
            int residentsMoving = r8w.ActiveResidentViews;
            yield return R9WalkTo(t0 + 11.0);
            yield return R7Shot(r8c, "r9_street_8_ruin_persist.png");
            int res2 = r8w.ResidualCount;
            int hDone2 = r8w.CollapseState(h1);
            Check("r9 street h1+h2 collapse sequentially", hDone1 == 2 && h2Done == 2, "h1=" + hDone1 + " h2=" + h2Done);
            Check("r9 street same-model pair completed", h3Done == 2 && h4Done == 2, "h3=" + h3Done + " h4=" + h4Done);
            Check("r9 street residuals persist until ending", res1 > 0 && res2 >= res1 && hDone2 == 2, "res1=" + res1 + " res2=" + res2);
            Check("r9 street destroyed house window light off", glow1 <= 0.001f, "glow=" + glow1.ToString("0.###", CultureInfo.InvariantCulture));
            Check("r9 street residents visible on streets", residentsMoving > 10, "res=" + residentsMoving);
            ev["residuals_at_8_4"] = res1;
            ev["residuals_at_11"] = res2;
            ev["residents"] = residentsMoving;
            ev["art03_report"] = r8w.CollapseReport();
            ev["art03"] = r8w.collapseSeq.Report();
            ev["lighting"] = r8w.BattleLightingReport();
            ev["sim_time_end"] = Math.Round(r8c.sim.now, 2);
            R6Write("r9_street.json", ev);
            Check("r9 street mixed includes legacy shop", shop1 >= 0 && !r8w.HasSequenceArt(shop1), "shop1=" + shop1);
            Debug.Log("[R9Scenario] street done residual=" + res2 + " residents=" + residentsMoving);
        }

        IEnumerator R9LightMode()
        {
            var report = new Dictionary<string, object> { ["mode"] = "light", ["fixture"] = R7Day10Mode.FixtureName, ["presets"] = new List<object>() };
            var houses = R9HousesByDistance(54f, 42f);
            var frameBis = new List<int>();
            for (int i = 0; i < houses.Count && i < 6; i++) frameBis.Add(houses[i]);
            int shop1 = R9NearestShop(50f, 50f, false, null);
            if (shop1 >= 0) frameBis.Add(shop1);
            Vector3 center;
            float ortho = R8Frame(frameBis, 1.20f, -0.25f, 1.85f, 1.14f, out center);
            yield return R8FrameCamera(center, ortho);
            // all-building overview camera
            var all = new List<int>();
            for (int i = 0; i < r8c.snap.buildings.Count; i++) if (r8c.snap.buildings[i].kind != D10.BuildingKind.Road) all.Add(i);
            var presets = (List<object>)report["presets"];
            r8w.ApplyDayPreviewLook();
            yield return R8RunFor(0.2f);
            yield return R8FrameCamera(center, ortho);
            yield return R8RunFor(0.5f);
            yield return R7Shot(r8c, "r9_light_day_street.png");
            r8w.ApplyR9BattleLightingNow(0);
            yield return R8RunFor(0.5f);
            yield return R7Shot(r8c, "r9_light_A_street.png");
            Vector3 oc; float oo = R8Frame(all, 0.6f, -0.25f, 0.85f, 1.12f, out oc);
            yield return R8FrameCamera(oc, oo);
            yield return R8RunFor(0.4f);
            yield return R7Shot(r8c, "r9_light_A_overview.png");
            r8w.ApplyR9BattleLightingNow(1);
            yield return R8RunFor(0.5f);
            yield return R7Shot(r8c, "r9_light_B_overview.png");
            yield return R8FrameCamera(center, ortho);
            yield return R8RunFor(0.5f);
            yield return R7Shot(r8c, "r9_light_B_street.png");
            for (int i = 0; i < 2; i++)
            {
                var d = R9BattleLighting.Describe(i);
                d["shots"] = new List<object> { "r9_light_" + (i == 0 ? "A" : "B") + "_street.png", "r9_light_" + (i == 0 ? "A" : "B") + "_overview.png" };
                presets.Add(d);
            }
            report["applied"] = r8w.BattleLightingReport();
            report["camera"] = new List<object> { Math.Round(center.x, 3), Math.Round(center.y, 3), Math.Round(ortho, 3) };
            report["overview"] = new List<object> { Math.Round(oc.x, 3), Math.Round(oc.y, 3), Math.Round(oo, 3) };
            R6Write("r9_light.json", report);
            Check("r9 light presets applied", r8w.BattleLightOn && r8w.BattleLightingReport()["blend"].Equals(1.0), r8w.BattleLightingReport()["preset"] as string);
        }

        IEnumerator R9CamMode()
        {
            var report = new Dictionary<string, object> { ["mode"] = "cam", ["fixture"] = R7Day10Mode.FixtureName };
            R9CameraDirector dir = r8c.cameraDirector;
            Check("r9 cam director exists", dir != null, "");
            if (dir == null) yield break;
            CameraController cc = cam != null ? cam.GetComponent<CameraController>() : null;
            float wt = Time.unscaledTime + 14f;
            while (Time.unscaledTime < wt && !dir.Started && (r8c.opening == null || r8c.opening.Active))
            {
                dir.Tick();
                if (r8c.hud != null) r8c.hud.Tick();
                yield return null;
            }
            for (int i = 0; i < 8; i++) { dir.Tick(); if (r8c.hud != null) r8c.hud.Tick(); yield return null; }
            Check("r9 cam auto starts after opening", dir.Started && !dir.ManualPaused, "shot=" + dir.ShotType + " started=" + dir.Started);
            Vector3 p0 = cam.transform.position;
            report["start"] = new Dictionary<string, object> { ["shot"] = dir.ShotType, ["pos"] = new List<object> { Math.Round(p0.x, 2), Math.Round(p0.y, 2) }, ["ortho"] = Math.Round(cam.orthographicSize, 2) };
            if (cc != null) cc.ExternalPan(new Vector2(140f, 50f));
            dir.Tick();
            yield return null;
            bool paused = dir.ManualPaused;
            for (int i = 0; i < 24; i++) { if (r8c.hud != null) r8c.hud.Tick(); yield return null; }
            bool pillShown = r8c.hud != null && r8c.hud.AutoPausedShown && r8c.hud.AutoGroupAlpha > 0.5f;
            Check("r9 cam manual drag pauses auto", paused, "manualPaused=" + paused + " shot=" + dir.ShotType);
            Check("r9 cam resume entry visible while paused", pillShown, "shown=" + (r8c.hud != null && r8c.hud.AutoPausedShown) + " alpha=" + (r8c.hud != null ? r8c.hud.AutoGroupAlpha : -1f));
            if (r8c.hud != null && r8c.hud.OnResumeAuto != null) r8c.hud.OnResumeAuto();
            for (int i = 0; i < 8; i++) { dir.Tick(); if (r8c.hud != null) r8c.hud.Tick(); yield return null; }
            Check("r9 cam resume returns to auto overview", !dir.ManualPaused && dir.ShotType == "overview", "paused=" + dir.ManualPaused + " shot=" + dir.ShotType);
            bool sh0 = dir.ShakeEnabled;
            if (r8c.hud != null && r8c.hud.OnToggleShake != null) r8c.hud.OnToggleShake();
            bool sh1 = dir.ShakeEnabled;
            if (r8c.hud != null && r8c.hud.OnToggleShake != null) r8c.hud.OnToggleShake();
            Check("r9 cam shake toggle works", sh0 != sh1 && dir.ShakeEnabled == sh0, "before=" + sh0 + " after=" + sh1);
            report["end"] = dir.Report();
            report["hud"] = new Dictionary<string, object> { ["autoPausedShown"] = r8c.hud != null && r8c.hud.AutoPausedShown, ["autoAlpha"] = r8c.hud != null ? Math.Round(r8c.hud.AutoGroupAlpha, 2) : -1, ["shakeAlpha"] = r8c.hud != null ? Math.Round(r8c.hud.ShakeGroupAlpha, 2) : -1 };
            R6Write("r9_cam.json", report);
        }

        IEnumerator R9PerfMode()
        {
            var lib = r8w.collapseSeq;
            var houses = new Dictionary<string, List<int>>();
            var shops = new List<int>();
            var allPool = new List<int>();
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                D10.SnapshotBuilding b = r8c.snap.buildings[i];
                if (b.kind == D10.BuildingKind.Residence && b.uid >= 6000 && r8w.HasSequenceArt(i))
                {
                    string k = r8w.SeqDirOf(i);
                    if (!houses.ContainsKey(k)) houses[k] = new List<int>();
                    houses[k].Add(i); allPool.Add(i);
                }
                else if (b.kind == D10.BuildingKind.Shop && b.uid >= 7000 && r8w.HasSequenceArt(i)) { shops.Add(i); allPool.Add(i); }
            }
            r8w.ApplyR9BattleLightingNow(R9BattleLighting.ResolvePreset());
            Vector3 center;
            float ortho = R8Frame(allPool, 1.20f, -0.25f, 1.85f, 1.06f, out center);
            yield return R8FrameCamera(center, ortho);
            yield return R8RunFor(0.5f);
            r8ApplyRecorders();
            float baseSec = R8F("-r8base", 0.8f);
            var phases = new List<object>();
            int pi = 0;
            // pick largest same-seq house group
            string bigKey = null; int bigN = 0;
            foreach (var kv in houses) if (kv.Value.Count > bigN) { bigN = kv.Value.Count; bigKey = kv.Key; }
            string otherKey = null; int otherN = 0;
            foreach (var kv in houses) if (kv.Key != bigKey && kv.Value.Count > otherN) { otherN = kv.Value.Count; otherKey = kv.Key; }
            var used = new HashSet<int>();
            var t1 = new List<int>();
            if (bigN > 0) { t1.Add(houses[bigKey][0]); used.Add(t1[0]); }
            if (t1.Count > 0)
            {
                var ph = new Dictionary<string, object> { ["phase"] = pi, ["label"] = "same-model 1 house (" + bigKey + ")", ["n"] = t1.Count, ["sameSeq"] = true };
                yield return R8PerfPhase(pi, t1, baseSec, 2.9f, 0.35f, ph, true); phases.Add(ph); pi++;
                yield return R8RunFor(0.3f);
            }
            int sameN = Mathf.Min(R9I("-r9same", 8), bigN - 1);
            if (sameN > 0)
            {
                var t2 = houses[bigKey].GetRange(1, sameN);
                foreach (int bi in t2) used.Add(bi);
                var ph = new Dictionary<string, object> { ["phase"] = pi, ["label"] = "same-model " + sameN + " houses same sequence (" + bigKey + ")", ["n"] = t2.Count, ["sameSeq"] = true };
                yield return R8PerfPhase(pi, t2, baseSec, 2.9f, 0.35f, ph, true); phases.Add(ph); pi++;
                yield return R8RunFor(0.3f);
            }
            int varN = Mathf.Min(R9I("-r9variants", 6), otherN);
            if (varN > 0)
            {
                var t3 = houses[otherKey].GetRange(0, varN);
                var ph = new Dictionary<string, object> { ["phase"] = pi, ["label"] = "different-sequence same model " + varN + " houses (" + otherKey + ")", ["n"] = t3.Count, ["sameSeq"] = false };
                yield return R8PerfPhase(pi, t3, baseSec, 2.9f, 0.35f, ph, true); phases.Add(ph); pi++;
                yield return R8RunFor(0.3f);
            }
            // mixed: unused houses from bigKey + up to 4 distinct shop seqs
            var mixed = new List<int>();
            foreach (int bi in houses[bigKey]) if (!used.Contains(bi) && mixed.Count < 4) mixed.Add(bi);
            var shopByKey = new Dictionary<string, int>();
            foreach (int bi in shops) { string k = r8w.SeqDirOf(bi); if (!shopByKey.ContainsKey(k)) shopByKey[k] = bi; }
            foreach (var kv in shopByKey) if (mixed.Count < 8) mixed.Add(kv.Value);
            if (mixed.Count > 0)
            {
                var ph = new Dictionary<string, object> { ["phase"] = pi, ["label"] = "mixed residence+shop different models " + mixed.Count, ["n"] = mixed.Count, ["sameSeq"] = false };
                yield return R8PerfPhase(pi, mixed, baseSec, 2.9f, 0.35f, ph, true); phases.Add(ph); pi++;
                yield return R8RunFor(0.3f);
            }
            var dev = new Dictionary<string, object>
            {
                ["processor"] = SystemInfo.processorType, ["processor_count"] = SystemInfo.processorCount,
                ["graphics_device"] = SystemInfo.graphicsDeviceName, ["graphics_memory_mb"] = SystemInfo.graphicsMemorySize,
                ["system_memory_mb"] = SystemInfo.systemMemorySize, ["os"] = SystemInfo.operatingSystem,
                ["screen"] = Screen.width + "x" + Screen.height, ["aspect"] = Math.Round(cam != null ? cam.aspect : 0f, 3),
                ["quality"] = QualitySettings.names.Length > QualitySettings.GetQualityLevel() ? QualitySettings.names[QualitySettings.GetQualityLevel()] : "",
                ["v_sync"] = QualitySettings.vSyncCount, ["target_frame_rate"] = Application.targetFrameRate,
                ["main_thread_rec_valid"] = r8Main.Valid, ["gpu_rec_valid"] = r8Gpu.Valid,
            };
            R8DisposeRecorders();
            // post-battle release: final frames stay resident, non-final evicted
            int distinctKeys = 0;
            var distinct = new HashSet<string>();
            foreach (var ph in phases)
            {
                // count keys via pool buildings already collapsed in state 2
            }
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                if (r8w.CollapseState(i) == 2) { string k = r8w.SeqDirOf(i); if (distinct.Add(k)) distinctKeys++; }
            }
            var report = new Dictionary<string, object>
            {
                ["mode"] = "perf", ["fixture"] = R7Day10Mode.FixtureName, ["pool_houses"] = allPool.Count - shops.Count, ["pool_shops"] = shops.Count,
                ["house_groups"] = DictCounts(houses), ["camera_center"] = new List<object> { Math.Round(center.x, 3), Math.Round(center.y, 3) }, ["ortho"] = Math.Round(ortho, 3),
                ["device"] = dev, ["phases"] = phases,
                ["post"] = new Dictionary<string, object>
                {
                    ["collapsed_final_textures"] = lib.LoadedTextures, ["distinct_sequences_collapsed"] = distinctKeys,
                    ["texture_mb_after"] = Math.Round(lib.LoadedTextureBytes / 1048576.0, 2), ["evictions"] = lib.Evictions,
                    ["residual_sprites"] = r8w.ResidualCount,
                },
                ["art03_final"] = lib.Report(), ["art03_report"] = r8w.CollapseReport(),
                ["total_seconds"] = Math.Round(Time.unscaledTime - r8PerfT0, 1),
            };
            R6Write("r9_perf.json", report);
            Check("r9 perf post-battle textures released to final frames", lib.LoadedTextures == distinctKeys && lib.LoadedTextures <= 8, "loaded=" + lib.LoadedTextures + " distinct=" + distinctKeys + " evictions=" + lib.Evictions);
            Check("r9 perf async decode dominates", lib.SyncFallbacks <= 2, "async=" + lib.AsyncDecodes + " sync=" + lib.SyncFallbacks + " tasks=" + lib.TasksStarted);
        }

        static Dictionary<string, object> DictCounts(Dictionary<string, List<int>> d)
        {
            var o = new Dictionary<string, object>();
            foreach (var kv in d) o[kv.Key] = kv.Value.Count;
            return o;
        }

        void r8ApplyRecorders()
        {
            r8Draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            r8Batch = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            r8SetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            r8Tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            r8Main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
            r8Gpu = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "GPU Frame Time");
        }

        IEnumerator RunR9()
        {
            Application.runInBackground = true;
            float tStart = Time.unscaledTime;
            float speed = R8F("-r7Speed", 1f);
            R7BattleController c = null;
            float wait = 0f;
            while (wait < 30f && (c = R7BattleController.Instance) == null) { wait += Time.unscaledDeltaTime; yield return null; }
            r8StartupWait = wait;
            r8c = c;
            r8w = c != null ? c.world : null;
            Check("r9 controller started", c != null && c.initialized && r8w != null, "fixture=" + R7Day10Mode.FixtureName + " wait=" + Math.Round(wait, 2));
            if (c == null || r8w == null) yield break;
            yield return WaitReal(2.2f);
            float camWait = 0f;
            while (camWait < 30f && Camera.main == null) { camWait += Time.unscaledDeltaTime; yield return null; }
            cam = Camera.main;
            c.enabled = false;
            // keep scripted framing visible in the live window for non-cam modes
            if (c.cameraDirector != null && (R7Day10Mode.ArgValue("-r9mode") ?? "house") != "cam") c.cameraDirector.enabled = false;
            r8Speed = speed;
            r8ViewTime = c.sim.now;
            R8TickAt(r8ViewTime);
            r8PerfT0 = Time.unscaledTime;
            var lib = r8w.collapseSeq;
            Check("r9 art03 manifest loaded with house sequences", lib != null && lib.ManifestLoaded && lib.SequenceCount == 8
                && lib.Find("r53_courtyard_house", "SE") != null && lib.Find("r53_courtyard_house", "SE_B") != null
                && lib.Find("r53_courtyard_house", "SW") != null && lib.Find("r53_courtyard_house", "SW_B") != null,
                lib != null ? lib.Note + " count=" + lib.SequenceCount : "null");
            if (lib == null || !lib.ManifestLoaded) yield break;
            string mode = R7Day10Mode.ArgValue("-r9mode") ?? "house";
            if (mode == "house") yield return R9HouseMode();
            else if (mode == "street") yield return R9StreetMode();
            else if (mode == "light") yield return R9LightMode();
            else if (mode == "perf") yield return R9PerfMode();
            else if (mode == "cam") yield return R9CamMode();
            else Check("r9 mode " + mode, false, "unknown");
            Debug.Log("[R9Scenario] done mode=" + mode + " elapsed=" + F9Rel(tStart));
        }
    }
}
