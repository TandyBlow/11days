using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using EconomyR3;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace MobileUIR5
{
    // 真实渲染帧录制：异步显存回读 + 后台 JPG 编码
    public class R123FrameRecorder : MonoBehaviour
    {
        private static R123FrameRecorder inst;
        private static bool booted;
        private readonly List<Dictionary<string, object>> marks = new List<Dictionary<string, object>>();
        private string dir;
        private int fps = 30, q = 84;
        private float maxSec = 180f;
        private bool running;
        private int frames, frameNo;
        private double firstAt, lastAt;
        private float maxGap, startedReal;
        private int sessionId;

        private struct Job { public int idx, w, h, q; public GraphicsFormat fmt; public byte[] raw; public bool flip; }
        private BlockingCollection<Job> queue;
        private readonly List<Thread> workers = new List<Thread>();
        private volatile bool workerFailed, asyncFailed, flipRows;
        private RenderTexture rt;
        private double sumCapMs, sumEncMs, sumWriteMs;
        private int encN, capN;

        public static bool Recording => inst != null && inst.running;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            booted = true;
            string d = Arg("-r123record");
            if (string.IsNullOrEmpty(d)) return;
            int f = 30; int.TryParse(Arg("-r123fps") ?? "", out f);
            int jq = 84; int.TryParse(Arg("-r123q") ?? "", out jq);
            float mx = 180f; float.TryParse(Arg("-r123max") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out mx);
            Begin(d, f, jq, mx);
        }

        private static string Arg(string key)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
            return null;
        }

        public static void Begin(string d, int f = 30, int jq = 84, float mx = 180f)
        {
            if (inst == null)
            {
                var go = new GameObject("[R123FrameRecorder]");
                DontDestroyOnLoad(go);
                inst = go.AddComponent<R123FrameRecorder>();
            }
            inst.StartRecording(d, f, jq, mx);
        }

        public static void Mark(string name)
        {
            if (inst == null || !inst.running) return;
            inst.marks.Add(new Dictionary<string, object>
            {
                ["name"] = name, ["frame"] = inst.frames,
                ["rel_s"] = Math.Round(Time.unscaledTimeAsDouble - inst.firstAt, 3),
            });
        }

        public static void Stop()
        {
            if (inst != null) inst.StopRecording();
        }

        private void StartRecording(string d, int f, int jq, float mx)
        {
            if (running) StopRecording();
            sessionId++;
            dir = Path.GetFullPath(d);
            Directory.CreateDirectory(dir);
            fps = Mathf.Clamp(f <= 0 ? 30 : f, 1, 120);
            q = Mathf.Clamp(jq <= 0 ? 84 : jq, 30, 100);
            maxSec = mx > 1f ? mx : 180f;
            marks.Clear();
            frames = 0; frameNo = 0; maxGap = 0f; firstAt = 0.0; lastAt = 0.0;
            startedReal = Time.unscaledTime;
            sumCapMs = 0; sumEncMs = 0; sumWriteMs = 0; encN = 0; capN = 0;
            workerFailed = false; asyncFailed = !SystemInfo.supportsAsyncGPUReadback; flipRows = true;
            queue = new BlockingCollection<Job>(160);
            workers.Clear();
            for (int i = 0; i < 2; i++)
            {
                var th = new Thread(WorkerLoop) { IsBackground = true, Name = "R123Jpg" + i, Priority = System.Threading.ThreadPriority.BelowNormal };
                th.Start();
                workers.Add(th);
            }
            running = true;
            int sid = sessionId;
            StartCoroutine(CaptureLoop(sid));
        }

        private void StopRecording()
        {
            if (!running && frames == 0) return;
            running = false;
            sessionId++;
            try { if (queue != null) queue.CompleteAdding(); } catch { }
            try { foreach (var th in workers) th.Join(8000); } catch { }
            WriteMeta(false);
        }

        // 后台线程 JPG 编码；flipRows 由实测首帧方向决定
        private void WorkerLoop()
        {
            try
            {
                foreach (Job j in queue.GetConsumingEnumerable())
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    byte[] src = j.raw;
                    if (j.flip)
                    {
                        int stride = j.w * 4;
                        byte[] flipped = new byte[src.Length];
                        for (int y = 0; y < j.h; y++)
                            Buffer.BlockCopy(src, (j.h - 1 - y) * stride, flipped, y * stride, stride);
                        src = flipped;
                    }
                    byte[] jpg = ImageConversion.EncodeArrayToJPG(src, j.fmt, (uint)j.w, (uint)j.h, 0, j.q);
                    double t1 = sw.Elapsed.TotalMilliseconds;
                    if (jpg != null && jpg.Length > 0)
                        File.WriteAllBytes(Path.Combine(dir, "f_" + j.idx.ToString("D5") + ".jpg"), jpg);
                    double t2 = sw.Elapsed.TotalMilliseconds;
                    lock (marks)
                    {
                        sumEncMs += t1;
                        sumWriteMs += (t2 - t1);
                        encN++;
                    }
                }
            }
            catch (Exception ex) { workerFailed = true; Debug.LogWarning("[R123Rec] worker " + ex.Message); }
        }

        private void EnsureRt()
        {
            int w = Mathf.Max(2, Screen.width), h = Mathf.Max(2, Screen.height);
            if (rt != null && rt.width == w && rt.height == h) return;
            if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
            rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.name = "R123RecRT";
            rt.Create();
        }

        private IEnumerator CaptureLoop(int sid)
        {
            firstAt = 0.0; lastAt = 0.0;
            double interval = 1.0 / fps;
            double nextAt = Time.unscaledTimeAsDouble;
            double prevAt = nextAt;
            bool first = true;
            while (running && sid == sessionId)
            {
                yield return new WaitForEndOfFrame();
                if (!running || sid != sessionId) break;
                double now = Time.unscaledTimeAsDouble;
                if (now + 1e-6 < nextAt) continue;
                if (first) { firstAt = now; prevAt = now; first = false; }
                double gap = now - prevAt;
                if (gap > maxGap) maxGap = (float)gap;
                prevAt = now;
                nextAt += interval;
                if (nextAt < now - interval * 2.0) nextAt = now + interval;
                bool issued = false;
                double tc0 = Time.realtimeSinceStartupAsDouble;
                try
                {
                    EnsureRt();
                    int idx = frames;
                    if (!asyncFailed)
                    {
                        ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);
                        var fmt = rt.graphicsFormat;
                        int rw = rt.width, rh = rt.height;
                        AsyncGPUReadback.Request(rt, 0, r =>
                        {
                            if (sid != sessionId || !running) return;
                            if (r.hasError) { asyncFailed = true; Debug.LogWarning("[R123Rec] readback error"); return; }
                            try
                            {
                                byte[] raw = r.GetData<byte>().ToArray();
                                queue.Add(new Job { idx = idx, w = rw, h = rh, q = q, fmt = fmt, raw = raw, flip = flipRows });
                            }
                            catch (Exception ex) { Debug.LogWarning("[R123Rec] cb " + ex.Message); }
                        });
                        issued = true;
                    }
                }
                catch (Exception ex) { asyncFailed = true; Debug.LogWarning("[R123Rec] async " + ex.Message); }
                if (!issued)
                {
                    Texture2D tex = null;
                    try
                    {
                        tex = ScreenCapture.CaptureScreenshotAsTexture();
                        if (tex != null)
                        {
                            byte[] raw = tex.GetRawTextureData<byte>().ToArray();
                            int tw = tex.width, th = tex.height;
                            GraphicsFormat fmt = tex.graphicsFormat;
                            int idx = frames;
                            if (frameNo == 0) File.WriteAllBytes(Path.Combine(dir, "_ref0.jpg"), tex.EncodeToJPG(q));
                            Destroy(tex); tex = null;
                            if (workerFailed || queue == null)
                            {
                                byte[] jpg = ImageConversion.EncodeArrayToJPG(raw, fmt, (uint)tw, (uint)th, 0, q);
                                File.WriteAllBytes(Path.Combine(dir, "f_" + idx.ToString("D5") + ".jpg"), jpg);
                            }
                            else queue.Add(new Job { idx = idx, w = tw, h = th, q = q, fmt = fmt, raw = raw, flip = false });
                            issued = true;
                        }
                    }
                    catch (Exception ex) { Debug.LogWarning("[R123Rec] sync " + ex.Message); }
                    finally { if (tex != null) Destroy(tex); }
                }
                if (issued)
                {
                    frames++;
                    lastAt = now;
                    double tc1 = Time.realtimeSinceStartupAsDouble;
                    lock (marks) { sumCapMs += (tc1 - tc0) * 1000.0; capN++; }
                }
                frameNo++;
                if (Time.unscaledTime - startedReal > maxSec) break;
                if (frameNo % 150 == 0) WriteMeta(true);
            }
            running = false;
            try { if (queue != null) queue.CompleteAdding(); } catch { }
            try { foreach (var th in workers) th.Join(8000); } catch { }
            WriteMeta(false);
            Debug.Log("[R123Rec] done frames=" + frames + " seconds=" + RecSeconds().ToString("0.##") + " fps=" + ActualFps().ToString("0.##")
                + " size=" + Screen.width + "x" + Screen.height + " maxGap=" + maxGap.ToString("0.###") + " async=" + !asyncFailed);
        }

        private double RecSeconds() { return lastAt > firstAt ? lastAt - firstAt : 0.0; }
        private double ActualFps() { double s = RecSeconds(); return s > 0.05 ? (frames - 1) / s : 0.0; }

        private void WriteMeta(bool partial)
        {
            try
            {
                var m = new Dictionary<string, object>
                {
                    ["frames"] = frames, ["seconds"] = Math.Round(RecSeconds(), 3), ["actual_fps"] = Math.Round(ActualFps(), 3),
                    ["target_fps"] = fps, ["max_gap_s"] = Math.Round(maxGap, 3),
                    ["width"] = Screen.width, ["height"] = Screen.height, ["partial"] = partial,
                    ["async"] = !asyncFailed, ["flip_rows"] = flipRows,
                    ["worker_failed"] = workerFailed,
                    ["frames_on_disk"] = Directory.Exists(dir) ? Directory.GetFiles(dir, "f_*.jpg").Length : 0,
                    ["marks"] = marks,
                };
                lock (marks)
                {
                    m["avg_capture_ms"] = Math.Round(sumCapMs / Math.Max(1, capN), 2);
                    m["avg_encode_ms"] = Math.Round(sumEncMs / Math.Max(1, encN), 2);
                    m["avg_write_ms"] = Math.Round(sumWriteMs / Math.Max(1, encN), 2);
                }
                File.WriteAllText(Path.Combine(dir, "r123_record.json"), ER3Json.Write(m, true), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
