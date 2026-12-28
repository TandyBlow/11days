using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Day10R7;
using UnityEngine;
using UnityEngine.SceneManagement;
using D10 = Day10;

namespace MobileUIR5
{
    // R12.1.4: cold/repeat collapse performance matrix with per-frame op attribution.
    public partial class R5ScenarioRunner
    {
        class R1214Ops
        {
            public int rwC, dwC, dfC, rmC, dmC, slC, tcC, upC, spC, ftC, pmC, evC, rqC;
            public double rwMs, dwMs, dfMs, rmMs, dmMs, slMs, tcMs, upMs, spMs, ftMs, pmMs, evMs, rqMs;
            public int loads, asyncDecodes, syncFallbacks, tasks, suppressed, misses, evictions;

            public static R1214Ops Snap(R7CollapseSequenceLibrary l)
            {
                var o = new R1214Ops();
                o.rwC = l.ReadWorker.count; o.rwMs = l.ReadWorker.totalMs;
                o.dwC = l.DecodeWorker.count; o.dwMs = l.DecodeWorker.totalMs;
                o.dfC = l.DecodeFileWorker.count; o.dfMs = l.DecodeFileWorker.totalMs;
                o.rmC = l.ReadMain.count; o.rmMs = l.ReadMain.totalMs;
                o.dmC = l.DecodeMain.count; o.dmMs = l.DecodeMain.totalMs;
                o.slC = l.SyncLoadMain.count; o.slMs = l.SyncLoadMain.totalMs;
                o.tcC = l.TexCreateMain.count; o.tcMs = l.TexCreateMain.totalMs;
                o.upC = l.UploadMain.count; o.upMs = l.UploadMain.totalMs;
                o.spC = l.SpriteCreateMain.count; o.spMs = l.SpriteCreateMain.totalMs;
                o.ftC = l.FitMain.count; o.ftMs = l.FitMain.totalMs;
                o.pmC = l.PumpMain.count; o.pmMs = l.PumpMain.totalMs;
                o.evC = l.EvictMain.count; o.evMs = l.EvictMain.totalMs;
                o.rqC = l.RequestMain.count; o.rqMs = l.RequestMain.totalMs;
                o.loads = l.TotalLoads; o.asyncDecodes = l.AsyncDecodes; o.syncFallbacks = l.SyncFallbacks;
                o.tasks = l.TasksStarted; o.suppressed = l.SyncSuppressed; o.misses = l.FrameMisses; o.evictions = l.Evictions;
                return o;
            }

            public static R1214Ops Diff(R1214Ops a, R1214Ops b)
            {
                var o = new R1214Ops();
                o.rwC = b.rwC - a.rwC; o.rwMs = b.rwMs - a.rwMs; o.dwC = b.dwC - a.dwC; o.dwMs = b.dwMs - a.dwMs;
                o.dfC = b.dfC - a.dfC; o.dfMs = b.dfMs - a.dfMs; o.rmC = b.rmC - a.rmC; o.rmMs = b.rmMs - a.rmMs;
                o.dmC = b.dmC - a.dmC; o.dmMs = b.dmMs - a.dmMs; o.slC = b.slC - a.slC; o.slMs = b.slMs - a.slMs;
                o.tcC = b.tcC - a.tcC; o.tcMs = b.tcMs - a.tcMs; o.upC = b.upC - a.upC; o.upMs = b.upMs - a.upMs;
                o.spC = b.spC - a.spC; o.spMs = b.spMs - a.spMs; o.ftC = b.ftC - a.ftC; o.ftMs = b.ftMs - a.ftMs;
                o.pmC = b.pmC - a.pmC; o.pmMs = b.pmMs - a.pmMs; o.evC = b.evC - a.evC; o.evMs = b.evMs - a.evMs;
                o.rqC = b.rqC - a.rqC; o.rqMs = b.rqMs - a.rqMs;
                o.loads = b.loads - a.loads; o.asyncDecodes = b.asyncDecodes - a.asyncDecodes; o.syncFallbacks = b.syncFallbacks - a.syncFallbacks;
                o.tasks = b.tasks - a.tasks; o.suppressed = b.suppressed - a.suppressed; o.misses = b.misses - a.misses; o.evictions = b.evictions - a.evictions;
                return o;
            }

            static Dictionary<string, object> Row(string name, int count, double ms)
            {
                return new Dictionary<string, object> { ["name"] = name, ["count"] = count, ["total_ms"] = Math.Round(ms, 2), ["max_ms"] = 0.0 };
            }

            public Dictionary<string, object> ToDict()
            {
                var d = new Dictionary<string, object>();
                d["read_main"] = Row("read_main", rmC, rmMs);
                d["decode_main"] = Row("decode_main", dmC, dmMs);
                d["tex_create_main"] = Row("tex_create_main", tcC, tcMs);
                d["upload_main"] = Row("upload_main", upC, upMs);
                d["sprite_create_main"] = Row("sprite_create_main", spC, spMs);
                d["fit_main"] = Row("fit_main", ftC, ftMs);
                d["sync_load_main"] = Row("sync_load_main", slC, slMs);
                d["pump_main"] = Row("pump_main", pmC, pmMs);
                d["evict_main"] = Row("evict_main", evC, evMs);
                d["prefetch_request_main"] = Row("prefetch_request_main", rqC, rqMs);
                d["read_worker"] = Row("read_worker", rwC, rwMs);
                d["decode_worker"] = Row("decode_worker", dwC, dwMs);
                d["decode_file_worker"] = Row("decode_file_worker", dfC, dfMs);
                d["loads"] = new Dictionary<string, object>
                {
                    ["loads"] = loads, ["async_decodes"] = asyncDecodes, ["sync_fallbacks"] = syncFallbacks,
                    ["tasks_started"] = tasks, ["sync_suppressed"] = suppressed, ["frame_misses"] = misses, ["evictions"] = evictions,
                };
                return d;
            }

            public Dictionary<string, object> Flat()
            {
                return new Dictionary<string, object>
                {
                    ["read_main_ms"] = Math.Round(rmMs, 2), ["decode_main_ms"] = Math.Round(dmMs, 2),
                    ["tex_create_main_ms"] = Math.Round(tcMs, 2), ["upload_main_ms"] = Math.Round(upMs, 2),
                    ["sprite_create_main_ms"] = Math.Round(spMs, 2), ["fit_main_ms"] = Math.Round(ftMs, 2),
                    ["sync_load_main_ms"] = Math.Round(slMs, 2), ["pump_main_ms"] = Math.Round(pmMs, 2),
                    ["evict_main_ms"] = Math.Round(evMs, 2), ["prefetch_request_main_ms"] = Math.Round(rqMs, 2),
                    ["read_worker_ms"] = Math.Round(rwMs, 2), ["decode_worker_ms"] = Math.Round(dwMs, 2),
                    ["decode_file_worker_ms"] = Math.Round(dfMs, 2),
                    ["loads"] = loads, ["async_decodes"] = asyncDecodes, ["sync_fallbacks"] = syncFallbacks,
                    ["tasks_started"] = tasks, ["sync_suppressed"] = suppressed, ["frame_misses"] = misses, ["evictions"] = evictions,
                    ["uploads"] = upC, ["reads_main"] = rmC, ["decodes_main"] = dmC, ["tex_creates"] = tcC,
                    ["sprites_created"] = spC, ["fits"] = ftC, ["pump_calls"] = pmC, ["evict_calls"] = evC, ["requests"] = rqC,
                };
            }
        }

        class R1214Frame
        {
            public int round, idx, active;
            public float dtMs, unityDtMs, workMs;
            public int gc0s, gc1s, gc2s; public long allocS;
            public int gc0, gc1, gc2; public long alloc, managedBytes;
            public R1214Ops ops;
        }

        readonly StringBuilder r1214Csv = new StringBuilder();
        bool r1214CsvHeader;

        void R1214AppendCsv(int round, int idx, R1214Frame f)
        {
            if (!r1214CsvHeader)
            {
                r1214Csv.AppendLine("round,idx,dt_ms,unity_dt_ms,work_ms,active,gc0,gc1,gc2,alloc_bytes,managed_bytes,read_main_ms,decode_main_ms,tex_create_ms,upload_ms,sprite_create_ms,fit_ms,sync_load_ms,pump_ms,evict_ms,request_ms,worker_read_ms,worker_decode_ms,loads,uploads,tasks,suppressed,misses");
                r1214CsvHeader = true;
            }
            var o = f.ops;
            r1214Csv.Append(round).Append(',').Append(idx).Append(',')
                .Append(f.dtMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(f.unityDtMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(f.workMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',').Append(f.active).Append(',')
                .Append(f.gc0).Append(',').Append(f.gc1).Append(',').Append(f.gc2).Append(',').Append(f.alloc).Append(',').Append(f.managedBytes).Append(',')
                .Append(o.rmMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.dmMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.tcMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.upMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.spMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.ftMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.slMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.pmMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.evMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.rqMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.rwMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.dwMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(o.loads).Append(',').Append(o.upC).Append(',').Append(o.tasks).Append(',')
                .Append(o.suppressed).Append(',').Append(o.misses).AppendLine();
        }

        static long R1214AllocStart()
        {
            try { return GC.GetTotalMemory(false); } catch { return 0L; }
        }

        IEnumerator R1214PerfRound(string label, int round, List<int> targets, float seconds, Dictionary<string, object> block, int csvRound)
        {
            var lib = r8w.collapseSeq;
            R1212Reset();
            lib.BeginPhase();
            r8w.ResetSeqPerfCounters();
            R1214Ops opsStart = R1214Ops.Snap(lib);
            int loadedStart = lib.LoadedTextures;
            long loadedBytesStart = lib.LoadedTextureBytes;
            int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
            long allocRound0 = R1214AllocStart();
            long ws0, priv0, peak0; R8Mem(out ws0, out priv0, out peak0);
            long ualloc0 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(), ures0 = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            long gcm0 = GC.GetTotalMemory(false);

            double t0 = r8ViewTime;
            long ti = Stopwatch.GetTimestamp();
            foreach (int bi in targets) R8Inject(bi, t0);
            R8TickAt(t0);
            double injectMs = (Stopwatch.GetTimestamp() - ti) * 1000.0 / Stopwatch.Frequency;
            R1214Ops opsInject = R1214Ops.Diff(opsStart, R1214Ops.Snap(lib));
            var injectRow = new Dictionary<string, object> { ["label"] = "inject", ["frame_ms"] = Math.Round(injectMs, 2), ["work_ms"] = Math.Round(injectMs, 2) };
            foreach (var kv in opsInject.Flat()) injectRow[kv.Key] = kv.Value;

            var frames = new List<R1214Frame>();
            R1214Frame pending = null;
            float end = Time.unscaledTime + seconds;
            int completedAt = -1;
            float roundStartWall = Time.unscaledTime;
            long wallPrev = Stopwatch.GetTimestamp();
            while (Time.unscaledTime < end)
            {
                long wallNow = Stopwatch.GetTimestamp();
                float wallDt = pending != null ? (float)((wallNow - wallPrev) * 1000.0 / Stopwatch.Frequency) : 0f;
                wallPrev = wallNow;
                float dtNow = Time.unscaledDeltaTime * 1000f;
                int g0Now = GC.CollectionCount(0), g1Now = GC.CollectionCount(1), g2Now = GC.CollectionCount(2);
                long aNow = R1214AllocStart();
                if (pending != null)
                {
                    pending.dtMs = wallDt;
                    pending.unityDtMs = dtNow;
                    pending.gc0 = g0Now - pending.gc0s; pending.gc1 = g1Now - pending.gc1s; pending.gc2 = g2Now - pending.gc2s;
                    pending.alloc = aNow - pending.allocS;
                    pending.managedBytes = aNow;
                    frames.Add(pending);
                }
                var rec = new R1214Frame { round = csvRound, idx = frames.Count, gc0s = g0Now, gc1s = g1Now, gc2s = g2Now, allocS = aNow };
                R1214Ops before = R1214Ops.Snap(lib);
                long tw = Stopwatch.GetTimestamp();
                R8Step(Time.unscaledDeltaTime);
                rec.workMs = (float)((Stopwatch.GetTimestamp() - tw) * 1000.0 / Stopwatch.Frequency);
                rec.ops = R1214Ops.Diff(before, R1214Ops.Snap(lib));
                rec.active = r8w.ActiveCollapseCount;
                if (completedAt < 0 && r1214DoneCount(targets) == targets.Count) completedAt = (int)((Time.unscaledTime - roundStartWall) * 1000f);
                pending = rec;
                yield return null;
            }
            yield return null;
            {
                long wallNow = Stopwatch.GetTimestamp();
                float wallDt = pending != null ? (float)((wallNow - wallPrev) * 1000.0 / Stopwatch.Frequency) : 0f;
                float dtNow = Time.unscaledDeltaTime * 1000f;
                int g0Now = GC.CollectionCount(0), g1Now = GC.CollectionCount(1), g2Now = GC.CollectionCount(2);
                long aNow = R1214AllocStart();
                if (pending != null)
                {
                    pending.dtMs = wallDt;
                    pending.unityDtMs = dtNow;
                    pending.gc0 = g0Now - pending.gc0s; pending.gc1 = g1Now - pending.gc1s; pending.gc2 = g2Now - pending.gc2s;
                    pending.alloc = aNow - pending.allocS;
                    pending.managedBytes = aNow;
                    frames.Add(pending);
                }
            }
            R1214Ops opsTotal = R1214Ops.Diff(opsStart, R1214Ops.Snap(lib));
            long ws1, priv1, peak1; R8Mem(out ws1, out priv1, out peak1);
            long ualloc1 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(), ures1 = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            long gcm1 = GC.GetTotalMemory(false);
            long allocRound = R1214AllocStart() - allocRound0;

            var dts = new List<float>(); var works = new List<float>(); var unityDts = new List<float>();
            dts.Add((float)injectMs); works.Add((float)injectMs); unityDts.Add((float)injectMs);
            var spikes = new List<Dictionary<string, object>>();
            foreach (R1214Frame f in frames)
            {
                dts.Add(f.dtMs); works.Add(f.workMs); unityDts.Add(f.unityDtMs);
                R1214AppendCsv(csvRound, f.idx, f);
                if (f.dtMs > 100f || f.workMs > 100f)
                {
                    var row = new Dictionary<string, object>
                    {
                        ["label"] = "frame", ["idx"] = f.idx, ["frame_ms"] = Math.Round(f.dtMs, 2), ["work_ms"] = Math.Round(f.workMs, 2),
                        ["active"] = f.active, ["gc0"] = f.gc0, ["gc1"] = f.gc1, ["gc2"] = f.gc2, ["alloc_bytes"] = f.alloc,
                    };
                    foreach (var kv in f.ops.Flat()) row[kv.Key] = kv.Value;
                    spikes.Add(row);
                }
            }
            if (injectMs > 100.0) spikes.Add(injectRow);
            spikes.Sort((a, b) => Convert.ToDouble(b["frame_ms"]).CompareTo(Convert.ToDouble(a["frame_ms"])));
            // Top slow frames > 50ms even without 100ms spikes.
            var slow50 = new List<Dictionary<string, object>>();
            foreach (R1214Frame f in frames)
            {
                if (f.dtMs <= 50f && f.workMs <= 50f) continue;
                var row = new Dictionary<string, object>
                {
                    ["idx"] = f.idx, ["frame_ms"] = Math.Round(f.dtMs, 2), ["work_ms"] = Math.Round(f.workMs, 2), ["active"] = f.active,
                    ["gc0"] = f.gc0, ["gc1"] = f.gc1, ["gc2"] = f.gc2, ["alloc_bytes"] = f.alloc,
                };
                foreach (var kv in f.ops.Flat()) row[kv.Key] = kv.Value;
                slow50.Add(row);
            }
            slow50.Sort((a, b) => Convert.ToDouble(b["frame_ms"]).CompareTo(Convert.ToDouble(a["frame_ms"])));
            if (slow50.Count > 40) slow50.RemoveRange(40, slow50.Count - 40);

            string det; bool done = R1212AllDone(targets, out det);
            int doneCount = r1214DoneCount(targets);
            double waitMax = 0, waitSum = 0, stallMax = 0, stallSum = 0;
            var waits = new List<object>();
            foreach (int bi in targets)
            {
                double w = r8w.CollapseFirstFrameWaitMs(bi);
                double st = r8w.CollapseStallMs(bi);
                if (w < 0) w = -1;
                if (w > waitMax) waitMax = w;
                if (w >= 0) waitSum += w;
                if (st > stallMax) stallMax = st;
                if (st >= 0) stallSum += st;
                waits.Add(new Dictionary<string, object> { ["bi"] = bi, ["seq"] = r8w.SeqDirOf(bi), ["first_frame_wait_ms"] = Math.Round(w, 1), ["stall_ms"] = Math.Round(st, 1) });
            }
            block["label"] = label; block["round"] = round; block["targets"] = targets.Count;
            block["sequence_targets"] = targets.FindAll(b => r8w.HasSequenceArt(b)).Count;
            block["target_list"] = new List<object>(targets.ConvertAll(x => (object)x));
            block["frame_ms"] = R1212StatsMs(dts);
            block["unity_frame_ms"] = R1212StatsMs(unityDts);
            block["work_ms"] = R1212StatsMs(works);
            block["inject_ms"] = Math.Round(injectMs, 2);
            block["inject_ops"] = opsInject.ToDict();
            block["completed"] = done; block["done_count"] = doneCount; block["detail"] = det;
            block["completed_at_ms"] = completedAt;
            block["ops"] = opsTotal.ToDict();
            block["spikes_over_100"] = spikes;
            block["slow_over_50"] = slow50;
            block["stalls"] = new Dictionary<string, object>
            {
                ["stall_frames"] = r8w.SeqStallFrames, ["stall_ms"] = Math.Round(r8w.SeqStallMs, 2), ["stall_max_ms"] = Math.Round(r8w.SeqStallMaxMs, 2),
                ["per_building_stall_ms_max"] = Math.Round(stallMax, 2), ["per_building_stall_ms_sum"] = Math.Round(stallSum, 2),
                ["first_frame_wait_ms_max"] = Math.Round(waitMax, 2), ["first_frame_wait_ms_avg"] = Math.Round(waitSum / Math.Max(1, targets.Count), 2),
                ["per_building"] = waits,
            };
            block["loads"] = new Dictionary<string, object>
            {
                ["phase_loads"] = lib.PhaseLoads, ["phase_load_ms"] = Math.Round(lib.PhaseLoadMs, 2), ["phase_max_load_ms"] = Math.Round(lib.PhaseMaxLoadMs, 2),
                ["total_loads"] = lib.TotalLoads, ["max_load_ms"] = Math.Round(lib.MaxLoadMs, 2),
                ["async_decodes"] = lib.AsyncDecodes, ["sync_fallbacks"] = lib.SyncFallbacks, ["tasks_started"] = lib.TasksStarted,
                ["decode_ms_total"] = Math.Round(lib.DecodeMsTotal, 1), ["decode_ms_max"] = Math.Round(lib.DecodeMsMax, 2),
                ["upload_ms_total"] = Math.Round(lib.UploadMsTotal, 1), ["upload_ms_max"] = Math.Round(lib.UploadMsMax, 2),
                ["pending_tasks"] = lib.PendingTasks, ["round_sync_fallbacks"] = opsTotal.syncFallbacks, ["round_sync_suppressed"] = opsTotal.suppressed,
                ["round_frame_misses"] = opsTotal.misses, ["round_loads"] = opsTotal.loads,
            };
            block["textures"] = new Dictionary<string, object>
            {
                ["loaded_at_start"] = loadedStart, ["loaded_bytes_at_start"] = loadedBytesStart,
                ["art03_loaded_at_end"] = lib.LoadedTextures, ["art03_bytes_at_end"] = lib.LoadedTextureBytes,
                ["art03_peak_textures"] = lib.PhasePeakTextures, ["art03_peak_bytes"] = lib.PhasePeakBytes,
                ["art03_evictions_phase"] = lib.PhaseEvictions, ["art03_evictions_total"] = lib.Evictions,
                ["art01_loaded_textures"] = r8w.Art01LoadedTextures, ["art01_bytes"] = r8w.Art01TextureBytes,
                ["art02_loaded_textures"] = r8w.art != null ? r8w.art.LoadedTextures : 0, ["art02_bytes"] = r8w.art != null ? r8w.art.LoadedTextureBytes : 0,
                ["sequence_detail"] = r1214SeqDetail(lib),
            };
            block["memory"] = new Dictionary<string, object>
            {
                ["ws_before_mb"] = Math.Round(ws0 / 1048576.0, 1), ["ws_after_mb"] = Math.Round(ws1 / 1048576.0, 1),
                ["private_before_mb"] = Math.Round(priv0 / 1048576.0, 1), ["private_after_mb"] = Math.Round(priv1 / 1048576.0, 1),
                ["peak_ws_mb"] = Math.Round(peak1 / 1048576.0, 1), ["managed_before_mb"] = Math.Round(gcm0 / 1048576.0, 2),
                ["managed_after_mb"] = Math.Round(gcm1 / 1048576.0, 2),
                ["unity_alloc_before_mb"] = Math.Round(ualloc0 / 1048576.0, 1), ["unity_alloc_after_mb"] = Math.Round(ualloc1 / 1048576.0, 1),
                ["unity_reserved_before_mb"] = Math.Round(ures0 / 1048576.0, 1), ["unity_reserved_after_mb"] = Math.Round(ures1 / 1048576.0, 1),
                ["gc0"] = GC.CollectionCount(0) - gc0, ["gc1"] = GC.CollectionCount(1) - gc1, ["gc2"] = GC.CollectionCount(2) - gc2,
                ["main_thread_alloc_bytes"] = allocRound,
            };
            Check("r1214 perf " + label + " completed", done, "done=" + doneCount + "/" + targets.Count + " " + det);
        }

        int r1214DoneCount(List<int> targets)
        {
            int n = 0;
            foreach (int bi in targets) if (r1214IsDone(bi)) n++;
            return n;
        }

        bool r1214IsDone(int bi)
        {
            var info = R1212Info(bi);
            if (info == null) return false;
            int cs = Convert.ToInt32(info["collapseState"]);
            bool done = cs == 2 || cs == 4;
            if (r8w.HasSequenceArt(bi) && Convert.ToInt32(info["frame"]) != Convert.ToInt32(info["lastFrame"])) done = false;
            if (!(bool)info["overlayActive"] || !(bool)info["originalsHidden"]) done = false;
            return done;
        }

        List<object> r1214SeqDetail(R7CollapseSequenceLibrary lib)
        {
            var list = new List<object>();
            var keys = new List<string>();
            foreach (int bi in R1212Buildings(null))
            {
                if (!r8w.HasSequenceArt(bi)) continue;
                string k = r8w.SeqDirOf(bi);
                if (!keys.Contains(k)) keys.Add(k);
            }
            foreach (string k in keys)
            {
                int hi = k.IndexOf('#');
                if (hi <= 0) continue;
                var seq = lib.Find(k.Substring(0, hi), k.Substring(hi + 1));
                if (seq != null) list.Add(new Dictionary<string, object> { ["key"] = seq.key, ["loaded"] = seq.textures.Count, ["uses"] = seq.uses, ["users"] = seq.users });
            }
            return list;
        }

        IEnumerator R1214TitleCycles(List<int> targets, float seconds, int cycles, Dictionary<string, object> report)
        {
            var list = new List<object>();
            report["title_cycles"] = list;
            for (int c = 1; c <= cycles; c++)
            {
                var block = new Dictionary<string, object>();
                yield return R1214PerfRound("title_cycle_" + c, -100 - c, targets, seconds, block, 200 + c);
                var entry = new Dictionary<string, object> { ["cycle"] = c, ["frame_ms"] = block["frame_ms"], ["inject_ms"] = block["inject_ms"],
                    ["loads"] = block["loads"], ["textures"] = block["textures"], ["memory"] = block["memory"] };
                report["art03_final"] = r8w.collapseSeq.Report();
                report["art03_collapse_report"] = r8w.CollapseReport();
                entry["before_title_textures"] = r8w.collapseSeq.LoadedTextures;
                entry["before_title_bytes"] = r8w.collapseSeq.LoadedTextureBytes;
                R7Day10Flow.RequestReturnToMenu();
                string menu = R7Day10Flow.ResolveMenuScene();
                float w = 0f;
                while (w < 20f && (R7BattleController.Instance != null || SceneManager.GetActiveScene().name != menu)) { w += Time.unscaledDeltaTime; yield return null; }
                yield return new WaitForSecondsRealtime(0.4f);
                long wsT, privT, peakT; R8Mem(out wsT, out privT, out peakT);
                entry["title_wait_s"] = Math.Round(w, 2);
                entry["title_scene"] = SceneManager.GetActiveScene().name;
                entry["title_live_textures"] = R7CollapseSequenceLibrary.LiveTextures;
                entry["title_live_bytes"] = R7CollapseSequenceLibrary.LiveTextureBytes;
                entry["title_ws_mb"] = Math.Round(wsT / 1048576.0, 1);
                entry["title_managed_mb"] = Math.Round(GC.GetTotalMemory(false) / 1048576.0, 2);
                Check("r1214 title cycle " + c + " released art03 textures", R7CollapseSequenceLibrary.LiveTextures == 0,
                    "live=" + R7CollapseSequenceLibrary.LiveTextures + " bytes=" + R7CollapseSequenceLibrary.LiveTextureBytes + " scene=" + entry["title_scene"]);
                list.Add(entry);
                if (c < cycles)
                {
                    float t0 = Time.unscaledTime;
                    SceneManager.LoadScene("SampleScene");
                    yield return null; yield return null;
                    R7BattleController c2 = null; float wait = 0f;
                    while (wait < 40f && ((c2 = R7BattleController.Instance) == null || !c2.initialized || c2.world == null)) { wait += Time.unscaledDeltaTime; yield return null; }
                    float settle = 0f;
                    while (settle < 0.8f && c2 != null && c2.initialized) { settle += Time.unscaledDeltaTime; yield return null; }
                    r8c = c2; r8w = c2 != null ? c2.world : null;
                    if (r8c != null && r8w != null)
                    {
                        r8c.enabled = false; r8Speed = 1f; r8ViewTime = r8c.sim.now; R8TickAt(r8ViewTime);
                    }
                    entry["reenter_s"] = Math.Round(Time.unscaledTime - t0, 2);
                    entry["reenter_ok"] = c2 != null && c2.initialized && r8w != null;
                    entry["reenter_init_ms"] = c2 != null ? Math.Round(c2.initMs, 1) : -1;
                    entry["reenter_loaded_textures"] = r8w != null && r8w.collapseSeq != null ? r8w.collapseSeq.LoadedTextures : -1;
                    entry["reenter_live_textures"] = R7CollapseSequenceLibrary.LiveTextures;
                    Check("r1214 title cycle " + c + " re-enter battle", c2 != null && c2.initialized && r8w != null, "wait=" + Math.Round(wait, 2));
                    yield return null;
                }
            }
            long wsE, privE, peakE; R8Mem(out wsE, out privE, out peakE);
            report["title_end_scene"] = SceneManager.GetActiveScene().name;
            report["title_end_live_textures"] = R7CollapseSequenceLibrary.LiveTextures;
            report["title_end_live_bytes"] = R7CollapseSequenceLibrary.LiveTextureBytes;
            report["title_end_ws_mb"] = Math.Round(wsE / 1048576.0, 1);
            report["title_end_managed_mb"] = Math.Round(GC.GetTotalMemory(false) / 1048576.0, 2);
        }

        IEnumerator RunR1214Perf()
        {
            string mode = R7Day10Mode.ArgValue("-r1214mode") ?? "cold";
            int n = R8I("-r1214n", 16);
            int rounds = R8I("-r1214rounds", mode == "repeat" ? 5 : 1);
            int cycles = R8I("-r1214cycles", mode == "repeat" ? 3 : 0);
            int titleCycles = R8I("-r1214titlecycles", mode == "repeat" ? 3 : 0);
            string group = R7Day10Mode.ArgValue("-r1214group") ?? "";
            float seconds = R8F("-r1214seconds", 3.3f);
            yield return R1212Begin();
            if (r8c == null || r8w == null) yield break;
            r8PerfT0 = Time.unscaledTime;
            var seqs = new List<int>();
            var distinct = new List<int>();
            var seenKeys = new HashSet<string>();
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                if (!r8w.HasSequenceArt(i)) continue;
                seqs.Add(i);
                string k = r8w.SeqDirOf(i);
                if (seenKeys.Add(k)) distinct.Add(i);
            }
            var all = R1212Buildings(null);
            var pool = new List<int>(distinct);
            foreach (int bi in seqs) if (!pool.Contains(bi)) pool.Add(bi);
            foreach (int bi in all) if (!pool.Contains(bi)) pool.Add(bi);
            int targetCount = Math.Min(Math.Max(1, n), pool.Count);
            var targets = pool.GetRange(0, targetCount);
            int seqTargets = targets.FindAll(bi => r8w.HasSequenceArt(bi)).Count;

            var report = new Dictionary<string, object>
            {
                ["schema"] = "r1214-perf-1", ["group"] = group, ["mode"] = mode, ["n"] = n, ["rounds_requested"] = rounds,
                ["fixture"] = R7Day10Mode.FixtureName,
                ["device"] = new Dictionary<string, object>
                {
                    ["processor"] = SystemInfo.processorType, ["processor_count"] = SystemInfo.processorCount,
                    ["graphics"] = SystemInfo.graphicsDeviceName, ["graphics_memory_mb"] = SystemInfo.graphicsMemorySize,
                    ["system_memory_mb"] = SystemInfo.systemMemorySize, ["os"] = SystemInfo.operatingSystem,
                    ["resolution"] = Screen.width + "x" + Screen.height, ["v_sync"] = QualitySettings.vSyncCount,
                    ["target_frame_rate"] = Application.targetFrameRate, ["is_editor"] = Application.isEditor,
                },
                ["init_ms"] = Math.Round(r8c.initMs, 1),
                ["distinct_sequence_keys"] = seenKeys.Count,
                ["sequence_keys"] = new List<object>(seenKeys),
                ["sequence_buildings"] = seqs.Count,
                ["pool_size"] = pool.Count,
                ["targets"] = targetCount, ["sequence_targets"] = seqTargets,
                ["target_list"] = new List<object>(targets.ConvertAll(x => (object)x)),
                ["sync_suppressed_capable"] = r8w.collapseSeq != null && r8w.collapseSeq.suppressSyncLoad,
                ["art03_manifest_sequences"] = r8w.collapseSeq.SequenceCount,
                ["rounds"] = new List<object>(), ["cycles"] = new List<object>(),
                ["phase"] = "r1214", ["prep"] = r8c.report.ContainsKey("prep") ? r8c.report["prep"] : null,
            };
            var roundList = (List<object>)report["rounds"];
            Check("r1214 perf targets available", targets.Count == Math.Min(Math.Max(1, n), pool.Count) && seqTargets >= 1,
                "targets=" + targets.Count + " seq=" + seqTargets + " distinct=" + seenKeys.Count);

            if (mode == "repeat")
            {
                var warm = new Dictionary<string, object>();
                yield return R1214PerfRound("warmup", 0, targets, seconds, warm, 0);
                report["warmup"] = warm;
                yield return null;
            }
            for (int r = 1; r <= rounds; r++)
            {
                var block = new Dictionary<string, object>();
                string label = (mode == "repeat" ? "repeat_" : "cold_") + r;
                yield return R1214PerfRound(label, r, targets, seconds, block, r);
                block["csv_round"] = r;
                roundList.Add(block);
                yield return null;
            }
            var cycleList = (List<object>)report["cycles"];
            for (int c = 1; c <= cycles; c++)
            {
                var block = new Dictionary<string, object>();
                yield return R1214PerfRound("cycle_" + c, -c, targets, seconds, block, 100 + c);
                cycleList.Add(new Dictionary<string, object>
                {
                    ["cycle"] = c, ["textures"] = r8w.collapseSeq.LoadedTextures, ["bytes"] = r8w.collapseSeq.LoadedTextureBytes,
                    ["totalLoads"] = r8w.collapseSeq.TotalLoads, ["evictions"] = r8w.collapseSeq.Evictions,
                    ["frame_ms"] = block["frame_ms"], ["ws_mb"] = ((Dictionary<string, object>)block["memory"])["ws_after_mb"],
                    ["managed_mb"] = ((Dictionary<string, object>)block["memory"])["managed_after_mb"],
                    ["stalls"] = block["stalls"], ["spikes_over_100"] = block["spikes_over_100"],
                });
                yield return null;
            }
            if (titleCycles > 0)
            {
                yield return R1214TitleCycles(targets, seconds, titleCycles, report);
            }
            else
            {
                report["art03_final"] = r8w.collapseSeq.Report();
                report["art03_collapse_report"] = r8w.CollapseReport();
            }
            report["total_seconds"] = Math.Round(Time.unscaledTime - r8PerfT0, 1);
            R6Write("r1214_perf.json", report);
            try { File.WriteAllText(Path.Combine(outDir, "r1214_frames.csv"), r1214Csv.ToString(), new UTF8Encoding(false)); } catch { }
            UnityEngine.Debug.Log("[R1214Perf] done group=" + group + " mode=" + mode + " n=" + n + " rounds=" + rounds + " seqkeys=" + seenKeys.Count + " seconds=" + report["total_seconds"]);
        }
    }
}
