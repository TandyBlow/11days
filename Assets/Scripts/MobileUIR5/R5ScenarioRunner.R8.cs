using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Day10R7;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;
using D10 = Day10;

namespace MobileUIR5
{
    // R8: Art03 3D pre-rendered collapse checks (-r8mode show|dense|compare|perf).
    // The controller Update is disabled and this driver advances only the view clock in real time,
    // so the battle simulation is frozen and every collapse is reproducible for video and screenshots.
    public partial class R5ScenarioRunner
    {
        R7BattleController r8c;
        R7BattleWorld r8w;
        float r8StartupWait, r8PerfT0;
        double r8ViewTime;
        float r8Speed = 1f;
        ProfilerRecorder r8Draw, r8Batch, r8SetPass, r8Tri, r8Main, r8Gpu;
        readonly FrameTiming[] r8Ft = new FrameTiming[1];

        static float R8F(string key, float def)
        {
            string v = R7Day10Mode.ArgValue(key);
            float f;
            if (!string.IsNullOrEmpty(v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return f;
            return def;
        }

        static int R8I(string key, int def)
        {
            string v = R7Day10Mode.ArgValue(key);
            int n;
            if (!string.IsNullOrEmpty(v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            return def;
        }

        float r8CamX, r8CamY, r8CamOrtho;

        void R8ApplyCamera(Vector3 center, float ortho)
        {
            Camera c2 = Camera.main;
            if (c2 != null) cam = c2;
            if (cam == null) return;
            T7LoadPanLimits(cam.GetComponent<CameraController>());
            Vector3 p = cam.transform.position;
            p.x = Mathf.Clamp(center.x, t7PanMin.x, t7PanMax.x);
            p.y = Mathf.Clamp(center.y, t7PanMin.y, t7PanMax.y);
            cam.transform.position = p;
            cam.orthographicSize = Mathf.Clamp(ortho, 0.5f, 20f);
            r8CamX = p.x; r8CamY = p.y; r8CamOrtho = cam.orthographicSize;
        }

        // The game camera can re-drive position/zoom right after start; hold the framing until it sticks.
        IEnumerator R8FrameCamera(Vector3 center, float ortho)
        {
            float stable = 0f, total = 0f;
            while (total < 15f && stable < 0.5f)
            {
                R8ApplyCamera(center, ortho);
                yield return null;
                float dt = Time.unscaledDeltaTime;
                total += dt;
                bool ok = cam != null
                    && Mathf.Abs(cam.orthographicSize - r8CamOrtho) < 0.01f
                    && Mathf.Abs(cam.transform.position.x - r8CamX) < 0.01f
                    && Mathf.Abs(cam.transform.position.y - r8CamY) < 0.01f;
                stable = ok ? stable + dt : 0f;
            }
            Debug.Log("[R8Scenario] camera framed wait=" + total.ToString("0.00", CultureInfo.InvariantCulture) + "s stable=" + stable.ToString("0.00", CultureInfo.InvariantCulture) + "s");
        }

        float R8Frame(List<int> bis, float hx, float yMin, float yMax, float margin, out Vector3 center)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (int bi in bis)
            {
                D10.SnapshotBuilding b = r8c.snap.buildings[bi];
                Vector3 a = r8w.CellToWorld(b.x, b.y);
                minX = Mathf.Min(minX, a.x - hx); maxX = Mathf.Max(maxX, a.x + hx);
                minY = Mathf.Min(minY, a.y + yMin); maxY = Mathf.Max(maxY, a.y + yMax);
            }
            center = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f);
            float aspect = cam != null && cam.aspect > 0.1f ? cam.aspect : 16f / 9f;
            float h = maxY - minY, w = maxX - minX;
            return Mathf.Max(h * 0.5f, w * 0.5f / aspect) * margin;
        }

        bool R8IsSeq(int bi)
        {
            return r8w != null && r8w.HasSequenceArt(bi);
        }

        int R8FindSeq(string rid, string dir, List<int> skip)
        {
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                D10.SnapshotBuilding b = r8c.snap.buildings[i];
                if (b.kind != D10.BuildingKind.Shop) continue;
                if (skip != null && skip.Contains(i)) continue;
                string r = r8w.buildingArt.ResolveRid(b.styleId, b.uid, b.baseId);
                if (r != rid) continue;
                if (R7BuildingArtLibrary.DirectionFor(b) != dir) continue;
                if (!R8IsSeq(i)) continue;
                return i;
            }
            return -1;
        }

        void R8Inject(int bi, double t)
        {
            r8w.HandleEvent(new Dictionary<string, object>
            {
                ["type"] = "building_destroyed", ["building"] = bi, ["t"] = t, ["collapseSeconds"] = 0.6,
            });
        }

        void R8TickAt(double vt)
        {
            r8ViewTime = vt;
            r8w.Tick(r8ViewTime, r8c.sim.now, true, r8Speed, r8c.eventsSeen);
            if (r8c.hud != null) r8c.hud.Tick();
            if (r8c.debug != null) r8c.debug.Tick();
        }

        void R8Step(float dt)
        {
            R8TickAt(r8ViewTime + dt * r8Speed);
        }

        IEnumerator R8RunFor(float realSeconds)
        {
            float end = Time.unscaledTime + realSeconds;
            yield return null;
            while (Time.unscaledTime < end)
            {
                R8Step(Time.unscaledDeltaTime);
                yield return null;
            }
        }

        IEnumerator R8RunUntil(double vtEnd)
        {
            yield return null;
            while (r8ViewTime < vtEnd)
            {
                R8Step(Time.unscaledDeltaTime);
                yield return null;
            }
        }

        IEnumerator R8ShotsAt(double t0, double elapsed, string file)
        {
            double target = t0 + elapsed;
            if (r8ViewTime < target - 0.02) yield return R8RunUntil(target - 0.02);
            R8TickAt(target);
            yield return R7Shot(r8c, file);
        }

        IEnumerator R8ShowMode()
        {
            var report = new Dictionary<string, object>
            {
                ["mode"] = "show", ["fixture"] = R7Day10Mode.FixtureName, ["targets"] = new List<object>(),
            };
            string orderArg = R7Day10Mode.ArgValue("-r8order");
            string[] order = string.IsNullOrEmpty(orderArg)
                ? new[] { "clockSE", "clockSW", "tailorSE", "tailorSW" }
                : orderArg.Split(',');
            float ortho = R8F("-r8ortho", 1.35f);
            var used = new List<int>();
            var list = (List<object>)report["targets"];
            int doneCount = 0;
            foreach (string rawLabel in order)
            {
                string label = rawLabel.Trim();
                string rid = label.StartsWith("clock", StringComparison.Ordinal) ? "r60_clock_shop" : "r60_tailor";
                string dir = label.EndsWith("SW", StringComparison.Ordinal) ? "SW" : "SE";
                int bi = R8FindSeq(rid, dir, used);
                if (bi < 0) { Check("r8 show target " + label, false, "not found"); continue; }
                used.Add(bi);
                D10.SnapshotBuilding b = r8c.snap.buildings[bi];
                Vector3 anchor = r8w.CellToWorld(b.x, b.y);
                yield return R8FrameCamera(anchor + new Vector3(0f, 0.68f, 0f), ortho);
                yield return R8RunFor(0.9f);
                string before = r8w.CollapseDebug(bi);
                Check("r8 show " + label + " bound to art03", before.Contains("seq=yes") && r8w.CollapseState(bi) == 0, before + " @" + b.x + "," + b.y);
                R8TickAt(r8ViewTime);
                yield return R7Shot(r8c, "r8_show_" + label + "_0_intact.png");
                double t0 = r8ViewTime;
                R8Inject(bi, t0);
                float rem = r8w.RemainingCollapseSeconds(t0);
                Check("r8 show " + label + " collapse window 2.9s", rem > 2.75f && rem <= 2.9f + 1e-4f, "remaining=" + rem.ToString("0.###", CultureInfo.InvariantCulture));
                R8TickAt(t0);
                var entry = new Dictionary<string, object>
                {
                    ["label"] = label, ["rid"] = rid, ["dir"] = dir, ["building"] = bi, ["x"] = b.x, ["y"] = b.y,
                    ["t0"] = Math.Round(t0, 3), ["shots"] = new List<object>(),
                };
                string[] files = { "1_first", "2_early", "3_mid", "4_late" };
                double[] at = { 0.05, 0.3333, 1.2333, 2.0 };
                var shotRows = (List<object>)entry["shots"];
                for (int k = 0; k < files.Length; k++)
                {
                    yield return R8ShotsAt(t0, at[k], "r8_show_" + label + "_" + files[k] + ".png");
                    double el = r8ViewTime - t0;
                    int frame = r8w.CollapseFrameOf(bi);
                    int st = r8w.CollapseState(bi);
                    bool ident = r8w.CollapseOverlayIsIdentity(bi);
                    string dbg = r8w.CollapseDebug(bi);
                    shotRows.Add(new Dictionary<string, object>
                    {
                        ["file"] = "r8_show_" + label + "_" + files[k] + ".png", ["requested_elapsed"] = at[k],
                        ["elapsed"] = Math.Round(el, 4), ["state"] = st, ["frame"] = frame, ["identity"] = ident, ["debug"] = dbg,
                    });
                    if (k == 0) Check("r8 show " + label + " first frame", st == 1 && frame == 0 && ident, "frame=" + frame + " " + dbg);
                    if (k == 2) Check("r8 show " + label + " mid frame without tilt/squash", st == 1 && frame == 21 && ident, "frame=" + frame + " " + dbg);
                    if (k == 3) Check("r8 show " + label + " late frame without tilt/squash", st == 1 && frame == 29 && ident, "frame=" + frame + " " + dbg);
                    if (k == 1)
                    {
                        yield return R8ShotsAt(t0, 0.8, "r8_show_" + label + "_2b_drop.png");
                        shotRows.Add(new Dictionary<string, object>
                        {
                            ["file"] = "r8_show_" + label + "_2b_drop.png", ["requested_elapsed"] = 0.8,
                            ["elapsed"] = Math.Round(r8ViewTime - t0, 4), ["state"] = r8w.CollapseState(bi),
                            ["frame"] = r8w.CollapseFrameOf(bi), ["identity"] = r8w.CollapseOverlayIsIdentity(bi), ["debug"] = r8w.CollapseDebug(bi),
                        });
                    }
                }
                float guard = Time.unscaledTime + 4f;
                while (r8w.CollapseState(bi) != 2 && Time.unscaledTime < guard) { R8Step(Time.unscaledDeltaTime); yield return null; }
                double doneEl = r8ViewTime - t0;
                yield return R8RunFor(0.35f);
                R8TickAt(r8ViewTime);
                yield return R7Shot(r8c, "r8_show_" + label + "_5_ruin.png");
                int rframe = r8w.CollapseFrameOf(bi);
                int rst = r8w.CollapseState(bi);
                bool rident = r8w.CollapseOverlayIsIdentity(bi);
                string rdbg = r8w.CollapseDebug(bi);
                doneCount++;
                entry["done_elapsed"] = Math.Round(doneEl, 3);
                entry["ruin_debug"] = rdbg;
                entry["ruin_frame"] = rframe;
                entry["loaded_after_ruin"] = r8w.collapseSeq.LoadedTextures;
                entry["evictions"] = r8w.collapseSeq.Evictions;
                Check("r8 show " + label + " completed into permanent ruin", rst == 2 && rframe == 32 && rident, rdbg);
                Check("r8 show " + label + " done near 2.9s", doneEl >= 2.9 && doneEl <= 3.05, "done=" + doneEl.ToString("0.###", CultureInfo.InvariantCulture));
                Check("r8 show " + label + " only final frame resident", r8w.collapseSeq.LoadedTextures == doneCount, "loaded=" + r8w.collapseSeq.LoadedTextures + " expect=" + doneCount);
                list.Add(entry);
                yield return R8RunFor(0.4f);
            }
            report["art03"] = r8w.collapseSeq.Report();
            report["art03_report"] = r8w.CollapseReport();
            report["elapsed_seconds"] = Math.Round(Time.unscaledTime - r8PerfT0, 1);
            R6Write("r8_show.json", report);
            Check("r8 show all targets done", doneCount == order.Length, "done=" + doneCount + "/" + order.Length);
        }

        IEnumerator R8DenseMode()
        {
            var seqList = new List<int>();
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
                if (r8c.snap.buildings[i].kind == D10.BuildingKind.Shop && R8IsSeq(i)) seqList.Add(i);
            Check("r8 dense sequence buildings in fixture", seqList.Count >= 4, "n=" + seqList.Count);
            if (seqList.Count == 0) yield break;
            Vector3 center;
            float ortho = R8Frame(seqList, 0.92f, -0.22f, 1.58f, 1.06f, out center);
            yield return R8FrameCamera(center, ortho);
            yield return R8RunFor(0.9f);
            R8TickAt(r8ViewTime);
            yield return R7Shot(r8c, "r8_dense_0_intact.png");
            var lib = r8w.collapseSeq;
            lib.BeginPhase();
            int loadedBefore = lib.LoadedTextures;
            double t0 = r8ViewTime;
            foreach (int bi in seqList) R8Inject(bi, t0);
            R8TickAt(t0);
            yield return R8ShotsAt(t0, 0.05, "r8_dense_1_first.png");
            yield return R8ShotsAt(t0, 0.3333, "r8_dense_2_early.png");
            yield return R8ShotsAt(t0, 0.8, "r8_dense_2b_drop.png");
            yield return R8ShotsAt(t0, 1.2333, "r8_dense_3_mid.png");
            float w1 = Time.unscaledTime + 4f;
            while (r8w.ActiveCollapseCount > 0 && Time.unscaledTime < w1) { R8Step(Time.unscaledDeltaTime); yield return null; }
            double doneEl = r8ViewTime - t0;
            yield return R8RunFor(0.35f);
            R8TickAt(r8ViewTime);
            yield return R7Shot(r8c, "r8_dense_4_ruin.png");
            var states = new List<object>();
            int ok = 0;
            foreach (int bi in seqList)
            {
                int st = r8w.CollapseState(bi);
                if (st == 2) ok++;
                states.Add(new Dictionary<string, object> { ["building"] = bi, ["state"] = st, ["frame"] = r8w.CollapseFrameOf(bi), ["identity"] = r8w.CollapseOverlayIsIdentity(bi), ["debug"] = r8w.CollapseDebug(bi) });
            }
            Check("r8 dense all sequence collapses completed", ok == seqList.Count, "ok=" + ok + "/" + seqList.Count);
            Check("r8 dense completed near 2.9s", doneEl >= 2.9 && doneEl <= 3.15, "done=" + doneEl.ToString("0.###", CultureInfo.InvariantCulture));
            Check("r8 dense resident window stays small", lib.LoadedTextures == 4 && lib.PhasePeakTextures <= 32, "after=" + lib.LoadedTextures + " peak=" + lib.PhasePeakTextures);
            var report = new Dictionary<string, object>
            {
                ["mode"] = "dense", ["fixture"] = R7Day10Mode.FixtureName, ["ortho"] = Math.Round(ortho, 3), ["t0"] = Math.Round(t0, 3),
                ["count"] = seqList.Count, ["completed"] = ok, ["done_elapsed"] = Math.Round(doneEl, 3),
                ["loaded_before"] = loadedBefore, ["loaded_after"] = lib.LoadedTextures, ["evictions"] = lib.Evictions,
                ["phase_loads"] = lib.PhaseLoads, ["phase_load_ms"] = Math.Round(lib.PhaseLoadMs, 1), ["phase_max_load_ms"] = Math.Round(lib.PhaseMaxLoadMs, 2),
                ["phase_peak_textures"] = lib.PhasePeakTextures, ["phase_peak_mb"] = Math.Round(lib.PhasePeakBytes / 1048576.0, 2),
                ["states"] = states, ["art03"] = lib.Report(), ["art03_report"] = r8w.CollapseReport(),
            };
            R6Write("r8_dense.json", report);
        }

        IEnumerator R8CompareMode()
        {
            int rowY = R8I("-r8row", 52);
            var bis = new List<int>();
            var newOnes = new List<int>();
            var oldOnes = new List<int>();
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                D10.SnapshotBuilding b = r8c.snap.buildings[i];
                if (b.kind != D10.BuildingKind.Shop || b.y != rowY) continue;
                bis.Add(i);
                if (R8IsSeq(i)) newOnes.Add(i); else oldOnes.Add(i);
            }
            Check("r8 compare row has old and new shops", newOnes.Count >= 2 && oldOnes.Count >= 2, "new=" + newOnes.Count + " old=" + oldOnes.Count + " rowY=" + rowY);
            if (bis.Count == 0) yield break;
            Vector3 center;
            float ortho = R8Frame(bis, 1.15f, -0.30f, 1.95f, 1.06f, out center);
            yield return R8FrameCamera(center, ortho);
            yield return R8RunFor(0.9f);
            R8TickAt(r8ViewTime);
            yield return R7Shot(r8c, "r8_compare_0_intact.png");
            double t0 = r8ViewTime;
            foreach (int bi in bis) R8Inject(bi, t0);
            R8TickAt(t0);
            yield return R8ShotsAt(t0, 0.05, "r8_compare_1_first.png");
            yield return R8ShotsAt(t0, 0.30, "r8_compare_2_oldmid.png");
            yield return R8ShotsAt(t0, 1.2333, "r8_compare_3_newmid.png");
            float w1 = Time.unscaledTime + 4f;
            while (r8w.ActiveCollapseCount > 0 && Time.unscaledTime < w1) { R8Step(Time.unscaledDeltaTime); yield return null; }
            yield return R8RunFor(0.4f);
            R8TickAt(r8ViewTime);
            yield return R7Shot(r8c, "r8_compare_4_ruin.png");
            var states = new List<object>();
            int newDone = 0, oldDone = 0;
            foreach (int bi in bis)
            {
                int st = r8w.CollapseState(bi);
                string dbg = r8w.CollapseDebug(bi);
                bool isNew = newOnes.Contains(bi);
                if (isNew) { if (st == 2 && r8w.CollapseFrameOf(bi) == 32 && r8w.CollapseOverlayIsIdentity(bi)) newDone++; }
                else if (st == 4 && dbg.Contains("seqCollapse=False")) oldDone++;
                states.Add(new Dictionary<string, object>
                {
                    ["building"] = bi, ["isNew"] = isNew, ["state"] = st, ["frame"] = r8w.CollapseFrameOf(bi), ["debug"] = dbg,
                    ["rid"] = r8w.buildingArt.ResolveRid(r8c.snap.buildings[bi].styleId, r8c.snap.buildings[bi].uid, r8c.snap.buildings[bi].baseId),
                });
            }
            Check("r8 compare new shops use art03 sequence", newDone == newOnes.Count, "newDone=" + newDone + "/" + newOnes.Count);
            Check("r8 compare old shops keep legacy tilt/squash/fade", oldDone == oldOnes.Count, "oldDone=" + oldDone + "/" + oldOnes.Count);
            var report = new Dictionary<string, object>
            {
                ["mode"] = "compare", ["fixture"] = R7Day10Mode.FixtureName, ["rowY"] = rowY, ["ortho"] = Math.Round(ortho, 3), ["t0"] = Math.Round(t0, 3),
                ["new_count"] = newOnes.Count, ["old_count"] = oldOnes.Count, ["new_done"] = newDone, ["old_done"] = oldDone,
                ["states"] = states, ["art03"] = r8w.collapseSeq.Report(), ["art03_report"] = r8w.CollapseReport(),
            };
            R6Write("r8_compare.json", report);
        }

        class R8Samples
        {
            public readonly List<float> dt = new List<float>();
            public readonly List<float> cpu = new List<float>(), gpu = new List<float>(), mt = new List<float>();
            public readonly List<float> draw = new List<float>(), batch = new List<float>(), setpass = new List<float>(), tri = new List<float>();
            public readonly List<float> mainMs = new List<float>();
        }

        void R8Sample(R8Samples s)
        {
            s.dt.Add(Time.unscaledDeltaTime * 1000f);
            FrameTimingManager.CaptureFrameTimings();
            uint n = FrameTimingManager.GetLatestTimings(1, r8Ft);
            if (n > 0)
            {
                s.cpu.Add((float)r8Ft[0].cpuFrameTime);
                s.gpu.Add((float)r8Ft[0].gpuFrameTime);
                s.mt.Add((float)r8Ft[0].cpuMainThreadFrameTime);
            }
            if (r8Draw.Valid) s.draw.Add(r8Draw.LastValue);
            if (r8Batch.Valid) s.batch.Add(r8Batch.LastValue);
            if (r8SetPass.Valid) s.setpass.Add(r8SetPass.LastValue);
            if (r8Tri.Valid) s.tri.Add(r8Tri.LastValue);
            if (r8Main.Valid) s.mainMs.Add(r8Main.LastValue / 1e6f);
        }

        Dictionary<string, object> R8Stats(List<float> src, bool withOver)
        {
            var d = new Dictionary<string, object> { ["n"] = src.Count };
            if (src.Count == 0) return d;
            var sorted = new List<float>(src);
            sorted.Sort();
            double sum = 0;
            foreach (float x in sorted) sum += x;
            d["avg"] = Math.Round(sum / sorted.Count, 2);
            d["p50"] = Math.Round(sorted[Mathf.Clamp((int)(sorted.Count * 0.5f), 0, sorted.Count - 1)], 2);
            d["p95"] = Math.Round(sorted[Mathf.Clamp((int)(sorted.Count * 0.95f), 0, sorted.Count - 1)], 2);
            d["p99"] = Math.Round(sorted[Mathf.Clamp((int)(sorted.Count * 0.99f), 0, sorted.Count - 1)], 2);
            d["max"] = Math.Round(sorted[sorted.Count - 1], 2);
            if (withOver)
            {
                int o16 = 0, o33 = 0, o50 = 0;
                foreach (float x in src) { if (x > 16.7f) o16++; if (x > 33.4f) o33++; if (x > 50f) o50++; }
                d["over_16_7"] = o16; d["over_33_3"] = o33; d["over_50"] = o50;
            }
            return d;
        }

        Dictionary<string, object> R8PerfBlock(R8Samples s)
        {
            return new Dictionary<string, object>
            {
                ["frame_ms"] = R8Stats(s.dt, true),
                ["ft_cpu_ms"] = R8Stats(s.cpu, false),
                ["ft_gpu_ms"] = R8Stats(s.gpu, false),
                ["ft_main_thread_ms"] = R8Stats(s.mt, false),
                ["draw_calls"] = R8Stats(s.draw, false),
                ["batches"] = R8Stats(s.batch, false),
                ["setpass"] = R8Stats(s.setpass, false),
                ["triangles"] = R8Stats(s.tri, false),
                ["main_thread_rec_ms"] = R8Stats(s.mainMs, false),
            };
        }

        [StructLayout(LayoutKind.Sequential)]
        struct R8MemCounters
        {
            public uint cb, pageFaults;
            public UIntPtr peakWs, ws, quotaPeakPaged, quotaPaged, quotaPeakNonPaged, quotaNonPaged, pagefile, peakPagefile;
        }
        [DllImport("psapi.dll", SetLastError = true)]
        static extern bool GetProcessMemoryInfo(IntPtr hProcess, out R8MemCounters counters, uint size);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        // Release player Process.WorkingSet64/PrivateMemorySize64 return 0 under Mono; read Win32 counters.
        static void R8Mem(out long ws, out long privateBytes, out long peakWs)
        {
            ws = 0; privateBytes = 0; peakWs = 0;
            try
            {
                R8MemCounters c;
                if (GetProcessMemoryInfo(GetCurrentProcess(), out c, (uint)Marshal.SizeOf(typeof(R8MemCounters))))
                {
                    ws = (long)c.ws.ToUInt64();
                    privateBytes = (long)c.pagefile.ToUInt64();
                    peakWs = (long)c.peakWs.ToUInt64();
                }
            }
            catch { }
        }

        void R8DisposeRecorders()
        {
            if (r8Draw.Valid) r8Draw.Dispose();
            if (r8Batch.Valid) r8Batch.Dispose();
            if (r8SetPass.Valid) r8SetPass.Dispose();
            if (r8Tri.Valid) r8Tri.Dispose();
            if (r8Main.Valid) r8Main.Dispose();
            if (r8Gpu.Valid) r8Gpu.Dispose();
        }

        IEnumerator R8PerfPhase(int idx, List<int> targets, float baseSec, float collapseSec, float settleSec, Dictionary<string, object> phase, bool preHit = false)
        {
            var lib = r8w.collapseSeq;
            int async0 = lib.AsyncDecodes, sync0 = lib.SyncFallbacks, tasks0 = lib.TasksStarted;
            double upload0 = lib.UploadMsTotal, decode0 = lib.DecodeMsTotal;
            float w0 = Time.unscaledTime;
            while (r8w.ActiveCollapseCount > 0 && Time.unscaledTime - w0 < 10f) { R8Step(Time.unscaledDeltaTime); yield return null; }
            yield return R8RunFor(0.6f);
            lib.BeginPhase();
            int loadedStart = lib.LoadedTextures;
            var baseS = new R8Samples();
            float bEnd = Time.unscaledTime + baseSec;
            yield return null;
            while (Time.unscaledTime < bEnd)
            {
                R8Sample(baseS);
                R8Step(Time.unscaledDeltaTime);
                yield return null;
            }
            if (preHit)
            {
                double pt0 = r8ViewTime;
                foreach (int bi in targets) r8w.HandleEvent(new Dictionary<string, object> { ["type"] = "building_hit", ["building"] = bi, ["t"] = pt0, ["attackerUid"] = 0 });
                float pe = Time.unscaledTime + 0.45f;
                while (Time.unscaledTime < pe) { R8Step(Time.unscaledDeltaTime); yield return null; }
            }
            var colS = new R8Samples();
            var setS = new R8Samples();
            int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
            long ws0, priv0, peak0; R8Mem(out ws0, out priv0, out peak0);
            long ualloc0 = Profiler.GetTotalAllocatedMemoryLong(), gcm0 = GC.GetTotalMemory(false);
            double t0 = r8ViewTime;
            foreach (int bi in targets) R8Inject(bi, t0);
            R8TickAt(t0);
            float deadline = Time.unscaledTime + collapseSec + settleSec + 3f;
            yield return null;
            while (true)
            {
                double el = r8ViewTime - t0;
                if (el > collapseSec + 1e-6) R8Sample(setS); else R8Sample(colS);
                if (el >= collapseSec + settleSec) break;
                if (Time.unscaledTime > deadline) break;
                R8Step(Time.unscaledDeltaTime);
                yield return null;
            }
            long ws1, priv1, peak1; R8Mem(out ws1, out priv1, out peak1);
            long ualloc1 = Profiler.GetTotalAllocatedMemoryLong(), ures1 = Profiler.GetTotalReservedMemoryLong(), gcm1 = GC.GetTotalMemory(false);
            long art01b = (r8w.buildingArt != null ? r8w.buildingArt.LoadedTextureBytes : 0)
                + (r8w.worldArt != null ? r8w.worldArt.LoadedTextureBytes : 0);
            long art02b = r8w.art != null ? r8w.art.LoadedTextureBytes : 0;
            long art03b = lib.LoadedTextureBytes;
            int done = 0;
            var bad = new List<object>();
            foreach (int bi in targets)
            {
                int st = r8w.CollapseState(bi);
                if (st == 2 && r8w.CollapseFrameOf(bi) == 32) done++;
                else bad.Add(new Dictionary<string, object> { ["building"] = bi, ["state"] = st, ["frame"] = r8w.CollapseFrameOf(bi), ["debug"] = r8w.CollapseDebug(bi) });
            }
            phase["baseline"] = R8PerfBlock(baseS);
            phase["collapse"] = R8PerfBlock(colS);
            phase["settle"] = R8PerfBlock(setS);
            phase["completed"] = done;
            phase["bad"] = bad;
            phase["loads"] = new Dictionary<string, object>
            {
                ["count"] = lib.PhaseLoads, ["total_ms"] = Math.Round(lib.PhaseLoadMs, 1),
                ["max_ms"] = Math.Round(lib.PhaseMaxLoadMs, 2),
                ["avg_ms"] = lib.PhaseLoads > 0 ? Math.Round(lib.PhaseLoadMs / lib.PhaseLoads, 2) : 0.0,
                ["cumulative_loads"] = lib.TotalLoads, ["cumulative_max_ms"] = Math.Round(lib.MaxLoadMs, 2),
                ["async"] = lib.AsyncDecodes - async0, ["sync"] = lib.SyncFallbacks - sync0, ["tasks"] = lib.TasksStarted - tasks0,
                ["upload_total_ms"] = Math.Round(lib.UploadMsTotal - upload0, 1), ["decode_total_ms"] = Math.Round(lib.DecodeMsTotal - decode0, 1),
                ["pending"] = lib.PendingTasks, ["max_frame_upload_ms"] = Math.Round(lib.UploadMsMax, 2),
            };
            phase["textures"] = new Dictionary<string, object>
            {
                ["loaded_at_start"] = loadedStart, ["peak"] = lib.PhasePeakTextures,
                ["peak_mb"] = Math.Round(lib.PhasePeakBytes / 1048576.0, 2),
                ["after"] = lib.LoadedTextures, ["after_mb"] = Math.Round(lib.LoadedTextureBytes / 1048576.0, 2),
                ["evictions"] = lib.PhaseEvictions, ["frame_mb_rgba32"] = Math.Round(648.0 * 648.0 * 4.0 / 1048576.0, 3),
            };
            phase["memory"] = new Dictionary<string, object>
            {
                ["ws_before_mb"] = Math.Round(ws0 / 1048576.0, 1), ["ws_after_mb"] = Math.Round(ws1 / 1048576.0, 1),
                ["private_before_mb"] = Math.Round(priv0 / 1048576.0, 1), ["private_after_mb"] = Math.Round(priv1 / 1048576.0, 1),
                ["peak_ws_mb"] = Math.Round(peak1 / 1048576.0, 1),
                ["ws_delta_mb"] = Math.Round((ws1 - ws0) / 1048576.0, 2),
                ["private_delta_mb"] = Math.Round((priv1 - priv0) / 1048576.0, 2),
                ["vram_art03_loaded_mb"] = Math.Round(art03b / 1048576.0, 2),
                ["vram_art01_loaded_mb"] = Math.Round(art01b / 1048576.0, 2),
                ["vram_art02_loaded_mb"] = Math.Round(art02b / 1048576.0, 2),
                ["vram_textures_total_mb"] = Math.Round((art01b + art02b + art03b) / 1048576.0, 2),
                ["managed_before_mb"] = Math.Round(gcm0 / 1048576.0, 2), ["managed_after_mb"] = Math.Round(gcm1 / 1048576.0, 2),
                ["unity_alloc_before_mb"] = Math.Round(ualloc0 / 1048576.0, 1), ["unity_alloc_after_mb"] = Math.Round(ualloc1 / 1048576.0, 1),
                ["unity_reserved_after_mb"] = Math.Round(ures1 / 1048576.0, 1),
                ["gc0"] = GC.CollectionCount(0) - gc0, ["gc1"] = GC.CollectionCount(1) - gc1, ["gc2"] = GC.CollectionCount(2) - gc2,
            };
            Check("r8 perf phase " + idx + " n=" + targets.Count + " collapse done", done == targets.Count, "done=" + done + "/" + targets.Count);
        }

        IEnumerator R8PerfMode()
        {
            var lib = r8w.collapseSeq;
            var pool = new List<int>();
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                D10.SnapshotBuilding b = r8c.snap.buildings[i];
                if (b.kind == D10.BuildingKind.Shop && b.uid >= 5000 && R8IsSeq(i)) pool.Add(i);
            }
            string nsArg = R7Day10Mode.ArgValue("-r8ns") ?? "1,5,10,20,50";
            var ns = new List<int>();
            foreach (string p in nsArg.Split(','))
            {
                int v;
                if (int.TryParse(p.Trim(), out v) && v > 0) ns.Add(v);
            }
            int total = 0;
            foreach (int v in ns) total += v;
            Check("r8 perf pool covers requested phases", pool.Count >= total && ns.Count > 0, "pool=" + pool.Count + " need=" + total + " ns=" + nsArg);
            if (pool.Count < total || ns.Count == 0) yield break;
            Vector3 center;
            float ortho = R8Frame(pool, 0.92f, -0.22f, 1.58f, 1.04f, out center);
            yield return R8FrameCamera(center, ortho);
            yield return R8RunFor(0.5f);
            r8Draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            r8Batch = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            r8SetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            r8Tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            r8Main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
            r8Gpu = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "GPU Frame Time");
            float baseSec = R8F("-r8base", 0.8f);
            var phases = new List<object>();
            int cursor = 0;
            for (int pi = 0; pi < ns.Count; pi++)
            {
                int n = ns[pi];
                var targets = pool.GetRange(cursor, n);
                cursor += n;
                var phase = new Dictionary<string, object> { ["phase"] = pi, ["n"] = n };
                yield return R8PerfPhase(pi, targets, baseSec, 2.9f, 0.35f, phase);
                phases.Add(phase);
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
                ["draw_rec_valid"] = r8Draw.Valid, ["batch_rec_valid"] = r8Batch.Valid, ["setpass_rec_valid"] = r8SetPass.Valid, ["tri_rec_valid"] = r8Tri.Valid,
                ["main_thread_rec_valid"] = r8Main.Valid, ["gpu_rec_valid"] = r8Gpu.Valid,
                ["gpu_rec_last"] = r8Gpu.Valid ? (object)r8Gpu.LastValue : null,
            };
            R8DisposeRecorders();
            var report = new Dictionary<string, object>
            {
                ["mode"] = "perf", ["fixture"] = R7Day10Mode.FixtureName, ["ns"] = nsArg, ["pool_size"] = pool.Count,
                ["camera_center"] = new List<object> { Math.Round(center.x, 3), Math.Round(center.y, 3) }, ["ortho"] = Math.Round(ortho, 3),
                ["init_ms"] = Math.Round(r8c.initMs, 1), ["startup_wait_seconds"] = Math.Round(r8StartupWait, 2),
                ["device"] = dev, ["phases"] = phases,
                ["art03_final"] = lib.Report(), ["art03_report"] = r8w.CollapseReport(),
                ["total_seconds"] = Math.Round(Time.unscaledTime - r8PerfT0, 1),
            };
            R6Write("r8_perf.json", report);
        }

        IEnumerator RunR8()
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
            Check("r8 controller started", c != null && c.initialized && r8w != null, "fixture=" + R7Day10Mode.FixtureName + " wait=" + Math.Round(wait, 2));
            if (c == null || r8w == null) yield break;
            yield return WaitReal(2.2f);
            // Camera.main is null while the fixture town still loads; framing shots before it exists silently misses.
            float camWait = 0f;
            while (camWait < 30f && Camera.main == null) { camWait += Time.unscaledDeltaTime; yield return null; }
            cam = Camera.main;
            c.enabled = false;
            r8Speed = speed;
            r8ViewTime = c.sim.now;
            R8TickAt(r8ViewTime);
            r8PerfT0 = Time.unscaledTime;
            var lib = r8w.collapseSeq;
            Check("r8 art03 manifest loaded", lib != null && lib.ManifestLoaded && lib.SequenceCount >= 4 && lib.Find("r53_courtyard_house", "SE") != null, lib != null ? lib.Note + " count=" + lib.SequenceCount + " root=" + lib.AssetRoot : "null");
            if (lib == null || !lib.ManifestLoaded) yield break;
            string mode = R7Day10Mode.ArgValue("-r8mode") ?? "show";
            if (mode == "show") yield return R8ShowMode();
            else if (mode == "dense") yield return R8DenseMode();
            else if (mode == "compare") yield return R8CompareMode();
            else if (mode == "perf") yield return R8PerfMode();
            else Check("r8 mode " + mode, false, "unknown");
            Debug.Log("[R8Scenario] done mode=" + mode + " elapsed=" + F9Rel(tStart));
        }
    }
}
