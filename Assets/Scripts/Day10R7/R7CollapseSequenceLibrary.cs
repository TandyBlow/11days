using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // Art03 3D pre-rendered collapse sequences (non-uniform keyframe timing, shared textures, async PNG decode).
    public class R7CollapseSequenceLibrary
    {
        public const string ManifestResource = "Day10R7/collapse_manifest";
        public const string DefaultAssetSubdir = "Day10R7/Art03";

        public class Frame { public int index; public double t, duration; public string path; }

        public class DecodeJob { public byte[] pixels; public int w, h; public double ms; public bool ok, pooled; }
        public class JobState { public int status; public DecodeJob result; }
        class DecodeRequest { public Seq s; public int idx; public JobState state; public string path; }

        // R12.1.4 split timing counters (thread-safe Add for worker threads).
        public class OpStats
        {
            readonly object gate = new object();
            public int count; public double totalMs, maxMs;
            public void Add(double ms)
            {
                lock (gate) { count++; totalMs += ms; if (ms > maxMs) maxMs = ms; }
            }
            public Dictionary<string, object> Dict()
            {
                lock (gate)
                    return new Dictionary<string, object>
                    {
                        ["count"] = count, ["total_ms"] = Math.Round(totalMs, 2), ["max_ms"] = Math.Round(maxMs, 2),
                    };
            }
        }

        public class Seq
        {
            public string rid, dir, key;
            public float ppu = 500f, pivotX = 0.5f, pivotY = 0.041667f;
            public double duration = 2.9;
            public Frame[] frames;
            public bool[] loaded;
            public JobState[] jobs;
            public readonly Dictionary<int, Texture2D> textures = new Dictionary<int, Texture2D>();
            public readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();
            public int users;
            public int uses;
            public bool pinned;
            public double lastTouch;
            public bool firstFramePresent;
            public int LastIndex { get { return frames.Length - 1; } }
        }

        public bool ManifestLoaded { get; private set; }
        public string Note { get; private set; }
        public string AssetRoot { get; private set; }
        readonly Dictionary<string, Seq> seqs = new Dictionary<string, Seq>();
        readonly List<Seq> seqOrder = new List<Seq>();
        int pumpTurn;
        public int SequenceCount { get { return seqs.Count; } }
        public int LoadedTextures { get { int n = 0; foreach (var s in seqs.Values) n += s.textures.Count; return n; } }
        public long LoadedTextureBytes
        {
            get
            {
                long n = 0;
                foreach (var s in seqs.Values)
                    foreach (var t in s.textures.Values) if (t != null) n += (long)t.width * t.height * 4L;
                return n;
            }
        }
        public int PeakTextures { get; private set; }
        public long PeakTextureBytes { get; private set; }
        // R12.1.4: process-wide live sequence texture accounting for title-return checks.
        public static int LiveTextures { get; private set; }
        public static long LiveTextureBytes { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLiveStats() { LiveTextures = 0; LiveTextureBytes = 0; }
        static void AddLive(Texture2D tex)
        {
            if (tex == null) return;
            LiveTextures++;
            LiveTextureBytes += (long)tex.width * tex.height * 4L;
        }
        static void RemoveLive(Texture2D tex)
        {
            if (tex == null) return;
            LiveTextures = Math.Max(0, LiveTextures - 1);
            LiveTextureBytes = Math.Max(0, LiveTextureBytes - (long)tex.width * tex.height * 4L);
        }
        public int TotalLoads { get; private set; }
        public double TotalLoadMs { get; private set; }
        public double LastLoadMs { get; private set; }
        public double MaxLoadMs { get; private set; }
        public int Evictions { get; private set; }
        // R9 async decode stats.
        public int AsyncDecodes { get; private set; }
        public int SyncFallbacks { get; private set; }
        public int TasksStarted { get; private set; }
        public double DecodeMsTotal { get; private set; }
        public double DecodeMsMax { get; private set; }
        public double UploadMsTotal { get; private set; }
        public double UploadMsMax { get; private set; }
        public int PendingTasks { get { int n = 0; foreach (var s in seqs.Values) foreach (var j in s.jobs) if (j != null && Volatile.Read(ref j.status) != 2) n++; return n; } }
        // Per-phase counters for the perf scenario (BeginPhase resets only these).
        public int PhaseLoads { get; private set; }
        public double PhaseLoadMs { get; private set; }
        public double PhaseMaxLoadMs { get; private set; }
        public int PhaseEvictions { get; private set; }
        public int PhasePeakTextures { get; private set; }
        public long PhasePeakBytes { get; private set; }
        // R12.1.4 instrumentation and battle sync-suppression switch.
        public bool suppressSyncLoad;
        public int SyncSuppressed { get; private set; }
        public int FrameMisses { get; private set; }
        public readonly OpStats ReadWorker = new OpStats(), DecodeWorker = new OpStats(), DecodeFileWorker = new OpStats();
        public readonly OpStats ReadMain = new OpStats(), DecodeMain = new OpStats(), SyncLoadMain = new OpStats();
        public readonly OpStats TexCreateMain = new OpStats(), UploadMain = new OpStats();
        public readonly OpStats SpriteCreateMain = new OpStats(), FitMain = new OpStats();
        public readonly OpStats PumpMain = new OpStats(), EvictMain = new OpStats(), RequestMain = new OpStats();
        static double Since(long t0) { return (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency; }

        readonly ArrayPool<byte> bufPool = ArrayPool<byte>.Create(2 * 1024 * 1024, 2);
        readonly ConcurrentQueue<DecodeRequest> decodeQueue = new ConcurrentQueue<DecodeRequest>();
        readonly SemaphoreSlim decodeSignal = new SemaphoreSlim(0);
        int workersStarted;
        volatile bool disposed;
        const int DecodeWorkers = 6;

        void EnsureWorkers()
        {
            if (System.Threading.Interlocked.Exchange(ref workersStarted, 1) == 1) return;
            for (int i = 0; i < DecodeWorkers; i++)
            {
                // 后台线程，避免阻塞编辑器域重载与进程退出
                var t = new Thread(WorkerLoop) { IsBackground = true, Name = "R7CollapseDecode" + i };
                t.Start();
            }
        }

        void WorkerLoop()
        {
            while (true)
            {
                DecodeRequest req;
                if (!decodeQueue.TryDequeue(out req))
                {
                    if (disposed && decodeQueue.IsEmpty) return;
                    try { decodeSignal.Wait(100); } catch { }
                    continue;
                }
                if (req == null) continue;
                if (disposed) return;
                DecodeJob dj = DecodeFile(req.path);
                if (!ReferenceEquals(req.s.jobs[req.idx], req.state) || disposed)
                {
                    if (dj != null && dj.pooled && dj.pixels != null)
                    {
                        bufPool.Return(dj.pixels);
                        dj.pixels = null; dj.pooled = false;
                    }
                    continue;
                }
                req.state.result = dj;
                Volatile.Write(ref req.state.status, 2);
            }
        }

        public void BeginPhase()
        {
            PhaseLoads = 0; PhaseLoadMs = 0; PhaseMaxLoadMs = 0; PhaseEvictions = 0;
            PhasePeakTextures = LoadedTextures; PhasePeakBytes = LoadedTextureBytes;
        }

        public R7CollapseSequenceLibrary(string manifestResource = ManifestResource, string assetSubdir = DefaultAssetSubdir)
        {
            AssetRoot = Path.Combine(Application.streamingAssetsPath, assetSubdir);
            TextAsset ta = Resources.Load<TextAsset>(manifestResource);
            if (ta == null) { Note = "collapse manifest missing: " + manifestResource; return; }
            Dictionary<string, object> root;
            try { root = D10.Json.Parse(ta.text) as Dictionary<string, object>; }
            catch (Exception e) { Note = "collapse manifest parse failed: " + e.Message; return; }
            if (root == null) { Note = "collapse manifest empty"; return; }
            var all = root.ContainsKey("sequences") ? root["sequences"] as Dictionary<string, object> : null;
            if (all == null) { Note = "collapse manifest has no sequences"; return; }
            foreach (var kv in all)
            {
                var dirs = kv.Value as Dictionary<string, object>;
                if (dirs == null) continue;
                foreach (var dk in dirs)
                {
                    var sd = dk.Value as Dictionary<string, object>;
                    if (sd == null) continue;
                    var seq = new Seq { rid = kv.Key, dir = dk.Key, key = kv.Key + "#" + dk.Key };
                    seq.ppu = (float)D10.Json.Num(sd, "ppu", 500.0);
                    seq.duration = D10.Json.Num(sd, "durationSeconds", 2.9);
                    var piv = sd.ContainsKey("pivot") ? D10.Json.Arr(sd["pivot"]) : null;
                    if (piv != null && piv.Count >= 2)
                    {
                        seq.pivotX = (float)Convert.ToDouble(piv[0]);
                        seq.pivotY = (float)Convert.ToDouble(piv[1]);
                    }
                    var fr = sd.ContainsKey("frames") ? D10.Json.Arr(sd["frames"]) : null;
                    var list = new List<Frame>();
                    if (fr != null)
                    {
                        foreach (object fo in fr)
                        {
                            var fd = fo as Dictionary<string, object>;
                            if (fd == null) continue;
                            string rel = D10.Json.Str(fd, "file", "");
                            if (string.IsNullOrEmpty(rel)) continue;
                            list.Add(new Frame
                            {
                                index = list.Count,
                                t = D10.Json.Num(fd, "t", 0.0),
                                duration = D10.Json.Num(fd, "duration", 0.0),
                                path = Path.Combine(AssetRoot, rel.Replace('/', Path.DirectorySeparatorChar)),
                            });
                        }
                    }
                    if (list.Count == 0) continue;
                    seq.frames = list.ToArray();
                    seq.loaded = new bool[list.Count];
                    seq.jobs = new JobState[list.Count];
                    seq.firstFramePresent = File.Exists(seq.frames[0].path);
                    seqs[seq.key] = seq;
                    seqOrder.Add(seq);
                }
            }
            ManifestLoaded = seqs.Count > 0;
            Note = ManifestLoaded ? "art03 collapse sequences: " + seqs.Count : "collapse manifest has no usable sequences";
        }

        public Seq Find(string rid, string dir)
        {
            if (string.IsNullOrEmpty(rid) || string.IsNullOrEmpty(dir)) return null;
            Seq s;
            if (!seqs.TryGetValue(rid + "#" + dir, out s)) return null;
            return s.firstFramePresent ? s : null;
        }

        public bool HasFrame(Seq s, int idx)
        {
            return s != null && idx >= 0 && idx < s.frames.Length && File.Exists(s.frames[idx].path);
        }

        // Non-uniform hold: the displayed keyframe is the last one whose time <= elapsed.
        public int IndexAt(Seq s, double elapsed)
        {
            int n = s.frames.Length;
            for (int i = n - 1; i > 0; i--)
                if (elapsed + 1e-9 >= s.frames[i].t) return i;
            return 0;
        }

        public Sprite GetFrame(Seq s, int idx)
        {
            return GetFrame(s, idx, !suppressSyncLoad);
        }

        // R12.1.4: battle mode never blocks the main thread on a missing frame; inspect keeps sync load.
        public Sprite GetFrame(Seq s, int idx, bool allowSync)
        {
            if (s == null) return null;
            if (idx < 0) idx = 0;
            if (idx > s.LastIndex) idx = s.LastIndex;
            Sprite sp;
            if (s.sprites.TryGetValue(idx, out sp)) return sp;
            if (!allowSync)
            {
                if (!s.loaded[idx] && s.jobs[idx] == null) RequestFrame(s, idx);
                SyncSuppressed++;
                FrameMisses++;
                if (SyncLog.Count < 40) SyncLog.Add(s.key + ":" + idx + " suppressed");
                return null;
            }
            if (s.loaded[idx]) return null;
            if (s.jobs[idx] != null)
            {
                JobState st = s.jobs[idx];
                if (Volatile.Read(ref st.status) == 2)
                {
                    s.jobs[idx] = null;
                    DecodeJob dj = st.result;
                    if (dj != null && dj.ok) { Upload(s, idx, dj); if (s.sprites.TryGetValue(idx, out sp)) return sp; }
                    else
                    {
                        s.loaded[idx] = true;
                        Load(s, idx);
                        return s.sprites.TryGetValue(idx, out sp) ? sp : null;
                    }
                }
                Pump(s, 1);
                if (s.sprites.TryGetValue(idx, out sp)) return sp;
                if (SyncLog.Count < 40) SyncLog.Add(s.key + ":" + idx + " pending");
            }
            else if (SyncLog.Count < 40) SyncLog.Add(s.key + ":" + idx + " notrequested");
            Load(s, idx);
            return s.sprites.TryGetValue(idx, out sp) ? sp : null;
        }

        // ---------- pure C# PNG decoder (8-bit RGB/RGBA, non-interlaced), output bottom-up RGBA32 ----------
        public static byte[] DecodePng(byte[] data, out int w, out int h)
        {
            return DecodePngCore(data, data != null ? data.Length : 0, out w, out h, false, ArrayPool<byte>.Shared);
        }

        static byte[] DecodePngCore(byte[] data, int dataLen, out int w, out int h, bool poolOutput, ArrayPool<byte> pool)
        {
            w = 0; h = 0;
            if (data == null || dataLen < 33) return null;
            if (data[0] != 137 || data[1] != 80 || data[2] != 78 || data[3] != 71) return null;
            int pos = 8, colorType = -1, bitDepth = 0, interlace = 0, idatLen = 0;
            byte[] raw = null, idatBuf = null, cur = null, prev = null, outBuf = null;
            try
            {
                while (pos + 8 <= dataLen)
                {
                    int len = (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
                    string type = "" + (char)data[pos + 4] + (char)data[pos + 5] + (char)data[pos + 6] + (char)data[pos + 7];
                    pos += 8;
                    if (len < 0 || pos + len > dataLen) return null;
                    if (type == "IHDR")
                    {
                        w = (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
                        h = (data[pos + 4] << 24) | (data[pos + 5] << 16) | (data[pos + 6] << 8) | data[pos + 7];
                        bitDepth = data[pos + 8]; colorType = data[pos + 9]; interlace = data[pos + 12];
                    }
                    else if (type == "IDAT") idatLen += len;
                    else if (type == "IEND") break;
                    pos += len + 4;
                }
                if (w <= 0 || h <= 0 || w > 4096 || h > 4096 || bitDepth != 8 || interlace != 0 || (colorType != 6 && colorType != 2) || idatLen < 2) return null;
                int ch = colorType == 6 ? 4 : 3;
                int stride = w * ch, rawLen = (stride + 1) * h, outLen = w * h * 4;
                idatBuf = pool.Rent(idatLen);
                pos = 8; int ip = 0;
                while (pos + 8 <= dataLen)
                {
                    int len = (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
                    string type = "" + (char)data[pos + 4] + (char)data[pos + 5] + (char)data[pos + 6] + (char)data[pos + 7];
                    pos += 8;
                    if (type == "IDAT") { Buffer.BlockCopy(data, pos, idatBuf, ip, len); ip += len; }
                    else if (type == "IEND") break;
                    pos += len + 4;
                }
                raw = pool.Rent(rawLen);
                using (var ms = new MemoryStream(idatBuf, 2, Math.Max(0, ip - 2), false))
                using (var ds = new DeflateStream(ms, CompressionMode.Decompress, true))
                {
                    int got = 0;
                    while (got < rawLen)
                    {
                        int n = ds.Read(raw, got, rawLen - got);
                        if (n <= 0) break;
                        got += n;
                    }
                    if (got < rawLen) return null;
                }
                cur = pool.Rent(stride);
                prev = pool.Rent(stride);
                Array.Clear(prev, 0, stride);
                outBuf = pool.Rent(outLen);
                for (int y = 0; y < h; y++)
                {
                    int rp = y * (stride + 1);
                    int ft = raw[rp];
                    Buffer.BlockCopy(raw, rp + 1, cur, 0, stride);
                    if (ft == 1)
                    {
                        for (int i = ch; i < stride; i++) cur[i] = (byte)(cur[i] + cur[i - ch]);
                    }
                    else if (ft == 2)
                    {
                        for (int i = 0; i < stride; i++) cur[i] = (byte)(cur[i] + prev[i]);
                    }
                    else if (ft == 3)
                    {
                        for (int i = 0; i < stride; i++)
                        {
                            int a = i >= ch ? cur[i - ch] : 0;
                            cur[i] = (byte)(cur[i] + ((a + prev[i]) >> 1));
                        }
                    }
                    else if (ft == 4)
                    {
                        for (int i = 0; i < stride; i++)
                        {
                            int a = i >= ch ? cur[i - ch] : 0;
                            int b = prev[i];
                            int c = i >= ch ? prev[i - ch] : 0;
                            int p = a + b - c;
                            int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                            int pr = (pa <= pb && pa <= pc) ? a : (pb <= pc ? b : c);
                            cur[i] = (byte)(cur[i] + pr);
                        }
                    }
                    else if (ft != 0) return null;
                    int op = (h - 1 - y) * w * 4;
                    if (ch == 4) Buffer.BlockCopy(cur, 0, outBuf, op, w * 4);
                    else
                    {
                        for (int x = 0; x < w; x++)
                        {
                            outBuf[op + x * 4] = cur[x * 3];
                            outBuf[op + x * 4 + 1] = cur[x * 3 + 1];
                            outBuf[op + x * 4 + 2] = cur[x * 3 + 2];
                            outBuf[op + x * 4 + 3] = 255;
                        }
                    }
                    byte[] t = prev; prev = cur; cur = t;
                }
                if (poolOutput) { byte[] ret = outBuf; outBuf = null; return ret; }
                byte[] copy = new byte[outLen];
                Buffer.BlockCopy(outBuf, 0, copy, 0, outLen);
                return copy;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (idatBuf != null) pool.Return(idatBuf);
                if (raw != null) pool.Return(raw);
                if (cur != null) pool.Return(cur);
                if (prev != null) pool.Return(prev);
                if (outBuf != null) pool.Return(outBuf);
            }
        }

        DecodeJob DecodeFile(string path)
        {
            var sw = Stopwatch.StartNew();
            var j = new DecodeJob();
            byte[] fileBuf = null;
            try
            {
                if (!File.Exists(path)) { j.ms = sw.Elapsed.TotalMilliseconds; DecodeFileWorker.Add(j.ms); return j; }
                long t0 = Stopwatch.GetTimestamp();
                long flen = new FileInfo(path).Length;
                if (flen <= 0 || flen > 64 * 1024 * 1024) { ReadWorker.Add(Since(t0)); j.ms = sw.Elapsed.TotalMilliseconds; DecodeFileWorker.Add(j.ms); return j; }
                fileBuf = bufPool.Rent((int)flen);
                int gotBytes = 0;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    while (gotBytes < flen)
                    {
                        int n = fs.Read(fileBuf, gotBytes, (int)flen - gotBytes);
                        if (n <= 0) break;
                        gotBytes += n;
                    }
                }
                ReadWorker.Add(Since(t0));
                if (gotBytes != flen) { j.ms = sw.Elapsed.TotalMilliseconds; DecodeFileWorker.Add(j.ms); return j; }
                t0 = Stopwatch.GetTimestamp();
                int w, h;
                byte[] px = DecodePngCore(fileBuf, gotBytes, out w, out h, true, bufPool);
                DecodeWorker.Add(Since(t0));
                if (px != null) { j.pixels = px; j.w = w; j.h = h; j.ok = true; j.pooled = true; }
            }
            catch
            {
                if (j.pixels != null && j.pooled) { bufPool.Return(j.pixels); j.pixels = null; j.pooled = false; }
            }
            finally
            {
                if (fileBuf != null) bufPool.Return(fileBuf);
            }
            j.ms = sw.Elapsed.TotalMilliseconds;
            DecodeFileWorker.Add(j.ms);
            return j;
        }

        // ---------- async requests ----------
        public readonly List<string> SyncLog = new List<string>();

        public int RequestFrame(Seq s, int idx)
        {
            long t0 = Stopwatch.GetTimestamp();
            int r = RequestFrameInner(s, idx);
            RequestMain.Add(Since(t0));
            return r;
        }

        int RequestFrameInner(Seq s, int idx)
        {
            if (s == null || idx < 0 || idx > s.LastIndex) return 0;
            if (s.loaded[idx] || s.jobs[idx] != null) return 0;
            EnsureWorkers();
            var st = new JobState { status = 1 };
            s.jobs[idx] = st;
            decodeQueue.Enqueue(new DecodeRequest { s = s, idx = idx, state = st, path = s.frames[idx].path });
            decodeSignal.Release();
            TasksStarted++;
            return 1;
        }

        public int RequestWindow(Seq s, int from, int ahead)
        {
            if (s == null) return 0;
            int n = 0;
            int to = Math.Min(s.LastIndex, from + Math.Max(0, ahead));
            for (int i = Math.Max(0, from); i <= to; i++) n += RequestFrame(s, i);
            return n;
        }

        public int RequestOne(Seq s, int from, int to)
        {
            if (s == null) return 0;
            int b = Math.Min(s.LastIndex, to);
            for (int i = Math.Max(0, from); i <= b; i++)
            {
                if (s.loaded[i] || s.jobs[i] != null) continue;
                return RequestFrame(s, i);
            }
            return 0;
        }

        public int RequestStep(Seq s, int maxRequests, int cap = int.MaxValue)
        {
            if (s == null || maxRequests <= 0) return 0;
            int n = 0, lim = Math.Min(s.frames.Length, cap);
            for (int i = 0; i < lim && n < maxRequests; i++)
            {
                if (s.loaded[i] || s.jobs[i] != null) continue;
                n += RequestFrame(s, i);
            }
            return n;
        }

        // Upload finished decodes on the main thread (bounded per call).
        public int Pump(Seq s, int maxUploads = 1)
        {
            long t0 = Stopwatch.GetTimestamp();
            int r = PumpInner(s, maxUploads);
            PumpMain.Add(Since(t0));
            return r;
        }

        int PumpInner(Seq s, int maxUploads)
        {
            if (s == null || maxUploads <= 0) return 0;
            int done = 0;
            for (int i = 0; i < s.frames.Length && done < maxUploads; i++)
            {
                JobState st = s.jobs[i];
                if (st == null) continue;
                if (Volatile.Read(ref st.status) != 2) continue;
                s.jobs[i] = null;
                DecodeJob dj = st.result;
                if (dj != null && dj.ok) Upload(s, i, dj);
                else
                {
                    s.loaded[i] = true;
                    if (!suppressSyncLoad) Load(s, i);
                }
                done++;
            }
            return done;
        }

        // Round-robin bounded uploads with a frame time budget; at most one frame per sequence per pass.
        public int PumpAll(int maxUploads = 1, double budgetMs = 0)
        {
            int n = seqOrder.Count;
            if (n == 0 || maxUploads <= 0) return 0;
            long t0 = budgetMs > 0 ? Stopwatch.GetTimestamp() : 0;
            int done = 0, empty = 0, turn = pumpTurn;
            while (done < maxUploads && empty < n)
            {
                if (budgetMs > 0 && done > 0 && Since(t0) >= budgetMs) break;
                Seq s = seqOrder[turn];
                turn = (turn + 1) % n;
                int r = Pump(s, 1);
                if (r > 0) { done += r; empty = 0; }
                else empty++;
            }
            pumpTurn = turn;
            return done;
        }

        void Upload(Seq s, int idx, DecodeJob dj)
        {
            try
            {
                long t0 = Stopwatch.GetTimestamp();
                var tex = new Texture2D(dj.w, dj.h, TextureFormat.RGBA32, false);
                double texMs = Since(t0);
                TexCreateMain.Add(texMs);
                t0 = Stopwatch.GetTimestamp();
                GCHandle pin = default(GCHandle);
                try
                {
                    pin = GCHandle.Alloc(dj.pixels, GCHandleType.Pinned);
                    tex.LoadRawTextureData(pin.AddrOfPinnedObject(), dj.w * dj.h * 4);
                }
                finally { if (pin.IsAllocated) pin.Free(); }
                tex.Apply(false, false);
                double upMs = Since(t0);
                UploadMain.Add(upMs);
                double total = texMs + upMs;
                UploadMsTotal += total;
                if (total > UploadMsMax) UploadMsMax = total;
                FinishLoad(s, idx, tex, total, dj.ms, false);
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[R7Art03] upload failed " + s.frames[idx].path + ": " + e.Message);
                s.loaded[idx] = true;
            }
            finally
            {
                if (dj != null && dj.pooled && dj.pixels != null)
                {
                    bufPool.Return(dj.pixels);
                    dj.pixels = null;
                    dj.pooled = false;
                }
            }
        }

        void FinishLoad(Seq s, int idx, Texture2D tex, double loadMs, double decodeMs, bool sync)
        {
            s.loaded[idx] = true;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.name = "art03_" + s.key + "_" + idx;
            long t0 = Stopwatch.GetTimestamp();
            Sprite raw = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(s.pivotX, s.pivotY), s.ppu, 0, SpriteMeshType.FullRect);
            SpriteCreateMain.Add(Since(t0));
            t0 = Stopwatch.GetTimestamp();
            Sprite sp = R114VisualFit.FitSprite(raw, s.rid, s.dir == "SW" ? 1 : 0, 1f);
            sp.name = tex.name;
            if (sp != raw) { if (Application.isPlaying) UnityEngine.Object.Destroy(raw); else UnityEngine.Object.DestroyImmediate(raw); }
            FitMain.Add(Since(t0));
            Texture2D oldTex;
            if (s.textures.TryGetValue(idx, out oldTex) && oldTex != null) { RemoveLive(oldTex); Kill(oldTex); }
            s.textures[idx] = tex;
            AddLive(tex);
            s.sprites[idx] = sp;
            if (sync) SyncFallbacks++; else AsyncDecodes++;
            DecodeMsTotal += decodeMs;
            if (decodeMs > DecodeMsMax) DecodeMsMax = decodeMs;
            LastLoadMs = loadMs;
            TotalLoadMs += loadMs;
            TotalLoads++;
            if (loadMs > MaxLoadMs) MaxLoadMs = loadMs;
            PhaseLoads++;
            PhaseLoadMs += loadMs;
            if (loadMs > PhaseMaxLoadMs) PhaseMaxLoadMs = loadMs;
            long bytes = LoadedTextureBytes;
            if (bytes > PeakTextureBytes) PeakTextureBytes = bytes;
            if (bytes > PhasePeakBytes) PhasePeakBytes = bytes;
            int count = LoadedTextures;
            if (count > PeakTextures) PeakTextures = count;
            if (count > PhasePeakTextures) PhasePeakTextures = count;
        }

        bool Load(Seq s, int idx)
        {
            long tAll = Stopwatch.GetTimestamp();
            s.loaded[idx] = true;
            s.jobs[idx] = null;
            string path = s.frames[idx].path;
            if (!File.Exists(path)) { Note = "frame missing: " + path; return false; }
            try
            {
                long t0 = Stopwatch.GetTimestamp();
                byte[] bytes = File.ReadAllBytes(path);
                ReadMain.Add(Since(t0));
                t0 = Stopwatch.GetTimestamp();
                int w, h;
                byte[] px = DecodePng(bytes, out w, out h);
                double decMs = Since(t0);
                DecodeMain.Add(decMs);
                Texture2D tex;
                if (px != null)
                {
                    t0 = Stopwatch.GetTimestamp();
                    tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    TexCreateMain.Add(Since(t0));
                    t0 = Stopwatch.GetTimestamp();
                    tex.LoadRawTextureData(px);
                    tex.Apply(false, false);
                    UploadMain.Add(Since(t0));
                }
                else
                {
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!tex.LoadImage(bytes, false))
                    {
                        Kill(tex);
                        return false;
                    }
                }
                double total = Since(tAll);
                UploadMsTotal += total;
                if (total > UploadMsMax) UploadMsMax = total;
                FinishLoad(s, idx, tex, total, decMs, true);
                SyncLoadMain.Add(Since(tAll));
                return true;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[R7Art03] load failed " + path + ": " + e.Message);
                return false;
            }
        }

        // Ensure the playing frame and the next `ahead` frames are loaded (synchronous, at most `ahead`+1 loads).
        public int EnsureWindow(Seq s, int from, int ahead)
        {
            if (s == null) return 0;
            int loadedNow = 0;
            int to = Math.Min(s.LastIndex, from + Math.Max(0, ahead));
            for (int i = Math.Max(0, from); i <= to; i++)
                if (!s.loaded[i] && Load(s, i)) loadedNow++;
            return loadedNow;
        }

        // Load at most one missing frame in [from..to]; caller spreads loads across frames.
        public int PreloadOne(Seq s, int from, int to)
        {
            if (s == null) return 0;
            int b = Math.Min(s.LastIndex, to);
            for (int i = Math.Max(0, from); i <= b; i++)
            {
                if (s.loaded[i]) continue;
                Load(s, i);
                return 1;
            }
            return 0;
        }

        // Drip preload from frame 0, capped so repeated hits never pull the whole sequence into memory.
        public int PreloadStep(Seq s, int maxLoads, int cap = int.MaxValue)
        {
            if (s == null || maxLoads <= 0) return 0;
            int loadedNow = 0;
            int n = Math.Min(s.frames.Length, cap);
            for (int i = 0; i < n && loadedNow < maxLoads; i++)
            {
                if (s.loaded[i]) continue;
                Load(s, i);
                loadedNow++;
            }
            return loadedNow;
        }

        public void Touch(Seq s, double viewTime) { if (s != null) s.lastTouch = viewTime; }

        public void AddUser(Seq s) { if (s != null) { s.users++; s.uses++; anyUsed = true; } }

        // True once any collapse has started; speculative prefetch frames end at that point.
        public bool AnyUsed { get { return anyUsed; } }
        bool anyUsed;

        public void ReleaseUser(Seq s)
        {
            if (s == null) return;
            s.users = Math.Max(0, s.users - 1);
            if (s.users == 0 && !s.pinned) EvictNonFinal(s);
        }

        public void SetPinned(Seq s, bool on)
        {
            if (s == null || s.pinned == on) return;
            s.pinned = on;
            if (!on && s.users == 0) EvictNonFinal(s);
        }

        public void EvictNonFinal(Seq s)
        {
            if (s == null) return;
            int last = s.LastIndex;
            for (int i = 0; i < last; i++) Release(s, i);
        }

        // Evict frames that finished before the slowest active user of this sequence caught up.
        public int TrimBehind(Seq s, double minElapsed, double behind = 0.1)
        {
            if (s == null || minElapsed <= 0.0) return 0;
            double cut = minElapsed - behind;
            int last = s.LastIndex, n = 0;
            for (int i = 0; i < last; i++)
            {
                if (!s.textures.ContainsKey(i)) continue;
                if (s.frames[i].t + s.frames[i].duration >= cut) continue;
                if (Release(s, i)) n++;
            }
            return n;
        }

        bool Release(Seq s, int idx)
        {
            long t0 = Stopwatch.GetTimestamp();
            Texture2D tex;
            bool had = s.textures.TryGetValue(idx, out tex);
            s.jobs[idx] = null;
            Sprite sp;
            if (s.sprites.TryGetValue(idx, out sp)) { if (sp != null) Kill(sp); s.sprites.Remove(idx); }
            if (!had) { EvictMain.Add(Since(t0)); return false; }
            if (tex != null) { Kill(tex); RemoveLive(tex); }
            s.textures.Remove(idx);
            s.loaded[idx] = false;
            Evictions++;
            PhaseEvictions++;
            EvictMain.Add(Since(t0));
            return true;
        }

        public void ExpireIdle(double viewTime, double idle = 8.0)
        {
            foreach (var s in seqs.Values)
            {
                if (s.users > 0 || s.pinned || s.textures.Count == 0) continue;
                if (s.textures.Count == 1 && s.textures.ContainsKey(s.LastIndex)) continue;
                // Prefetch-only frames are speculative: drop them once any collapse has begun or after idle.
                bool prefetchOnly = s.uses == 0;
                double wait = (prefetchOnly && anyUsed) ? 0.0 : idle;
                if (viewTime - s.lastTouch < wait) continue;
                EvictNonFinal(s);
            }
        }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        public void Dispose()
        {
            disposed = true;
            try { decodeSignal.Release(DecodeWorkers); } catch { }
            foreach (var s in seqs.Values)
            {
                foreach (var kv in s.sprites) if (kv.Value != null) Kill(kv.Value);
                foreach (var kv in s.textures) if (kv.Value != null) { Kill(kv.Value); RemoveLive(kv.Value); }
                s.sprites.Clear();
                s.textures.Clear();
                if (s.jobs != null)
                {
                    for (int i = 0; i < s.jobs.Length; i++)
                    {
                        JobState st = s.jobs[i];
                        if (st != null && Volatile.Read(ref st.status) == 2 && st.result != null && st.result.pooled && st.result.pixels != null)
                        {
                            bufPool.Return(st.result.pixels);
                            st.result.pixels = null; st.result.pooled = false;
                        }
                        s.jobs[i] = null;
                    }
                }
                if (s.loaded != null) for (int i = 0; i < s.loaded.Length; i++) s.loaded[i] = false;
            }
        }

        public Dictionary<string, object> Report()
        {
            var list = new List<object>();
            foreach (var s in seqs.Values)
            {
                list.Add(new Dictionary<string, object>
                {
                    ["key"] = s.key, ["frames"] = s.frames.Length, ["duration"] = Math.Round(s.duration, 4),
                    ["ppu"] = Math.Round(s.ppu, 2), ["users"] = s.users, ["loaded"] = s.textures.Count,
                    ["loadedBytes"] = (long)s.textures.Count * 648L * 648L * 4L,
                });
            }
            return new Dictionary<string, object>
            {
                ["manifestLoaded"] = ManifestLoaded, ["assetRoot"] = AssetRoot,
                ["sequences"] = list, ["loadedTextures"] = LoadedTextures,
                ["loadedMb"] = Math.Round(LoadedTextureBytes / 1048576.0, 2),
                ["peakTextures"] = PeakTextures, ["peakMb"] = Math.Round(PeakTextureBytes / 1048576.0, 2),
                ["totalLoads"] = TotalLoads, ["totalLoadMs"] = Math.Round(TotalLoadMs, 1),
                ["lastLoadMs"] = Math.Round(LastLoadMs, 2), ["maxLoadMs"] = Math.Round(MaxLoadMs, 2),
                ["evictions"] = Evictions,
                ["asyncDecodes"] = AsyncDecodes, ["syncFallbacks"] = SyncFallbacks, ["tasksStarted"] = TasksStarted,
                ["decodeMsTotal"] = Math.Round(DecodeMsTotal, 1), ["decodeMsMax"] = Math.Round(DecodeMsMax, 2),
                ["uploadMsTotal"] = Math.Round(UploadMsTotal, 1), ["uploadMsMax"] = Math.Round(UploadMsMax, 2),
                ["pendingTasks"] = PendingTasks, ["syncLog"] = new List<object>(SyncLog),
                ["suppressSyncLoad"] = suppressSyncLoad, ["syncSuppressed"] = SyncSuppressed, ["frameMisses"] = FrameMisses,
                ["loadedTextureBytes"] = LoadedTextureBytes, ["peakTextureBytes"] = PeakTextureBytes,
                ["liveTextures"] = LiveTextures, ["liveTextureBytes"] = LiveTextureBytes,
                ["ops"] = new Dictionary<string, object>
                {
                    ["read_worker"] = ReadWorker.Dict(), ["decode_worker"] = DecodeWorker.Dict(), ["decode_file_worker"] = DecodeFileWorker.Dict(),
                    ["read_main"] = ReadMain.Dict(), ["decode_main"] = DecodeMain.Dict(), ["sync_load_main"] = SyncLoadMain.Dict(),
                    ["tex_create_main"] = TexCreateMain.Dict(), ["upload_main"] = UploadMain.Dict(),
                    ["sprite_create_main"] = SpriteCreateMain.Dict(), ["fit_main"] = FitMain.Dict(),
                    ["pump_main"] = PumpMain.Dict(), ["evict_main"] = EvictMain.Dict(), ["request_main"] = RequestMain.Dict(),
                },
            };
        }
    }
}
