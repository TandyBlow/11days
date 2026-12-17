using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FlashbackR6;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

public static class FlashbackR6HarnessBootstrap
{
    public static string Arg(string[] args, string key)
    {
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        string scen = Arg(args, "-fbR6scenario");
        if (string.IsNullOrEmpty(scen)) return;
        if (UnityEngine.Object.FindObjectOfType<FlashbackR6Harness>() != null) return;
        var go = new GameObject("[FlashbackR6Harness]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        var h = go.AddComponent<FlashbackR6Harness>();
        h.Init(scen, Arg(args, "-fbR6out") ?? Path.Combine(Application.persistentDataPath, "fbr6out"),
            Arg(args, "-fbR6videoDay"), Arg(args, "-fbR6w"), Arg(args, "-fbR6h"));
    }
}

public class FlashbackR6AudioTap : MonoBehaviour
{
    private static readonly List<float> buffer = new List<float>(48000 * 2 * 120);
    private static volatile bool recording;
    private static int sampleRate = 48000;
    private static int channelCount = 2;
    private static int savedFrames;
    private static FlashbackR6AudioTap instance;
    public static bool Recording => recording;
    public static int CapturedFrames { get { lock (buffer) return buffer.Count; } }

    private void Awake() { instance = this; }

    public static void EnsureAttached()
    {
        if (instance != null) return;
        var l = FindObjectOfType<AudioListener>();
        if (l == null) return;
        if (l.GetComponent<FlashbackR6AudioTap>() == null) l.gameObject.AddComponent<FlashbackR6AudioTap>();
    }

    public static void Begin()
    {
        if (recording) return;
        lock (buffer) buffer.Clear();
        recording = true;
    }

    public static void Stop() { recording = false; }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (!recording || instance != this) return;
        sampleRate = AudioSettings.outputSampleRate;
        channelCount = channels;
        lock (buffer)
        {
            for (int i = 0; i < data.Length; i++) buffer.Add(data[i]);
        }
    }

    public static void WriteWav(string path)
    {
        float[] copy;
        lock (buffer) copy = buffer.ToArray();
        int ch = channelCount > 0 ? channelCount : 2;
        int frames = copy.Length / ch;
        if (frames <= 0) return;
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            int dataBytes = frames * ch * 2;
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)ch);
            bw.Write(sampleRate);
            bw.Write(sampleRate * ch * 2);
            bw.Write((short)(ch * 2));
            bw.Write((short)16);
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);
            for (int i = 0; i < frames * ch; i++)
            {
                float v = Mathf.Clamp(copy[i], -1f, 1f);
                bw.Write((short)Mathf.RoundToInt(v * 32767f));
            }
        }
        savedFrames = frames;
    }

    public static string Summary()
    {
        return "audioTap frames=" + savedFrames + " sr=" + sampleRate + " ch=" + channelCount + " recording=" + recording;
    }
}

[Serializable]
public class FbCheck
{
    public string name;
    public bool ok;
    public string detail;
}

[Serializable]
public class FbHarnessReport
{
    public string scenario;
    public int pass;
    public int fail;
    public float elapsed;
    public List<FbCheck> checks = new List<FbCheck>();
    public List<string> info = new List<string>();
    public List<string> captured = new List<string>();
}

[Serializable]
public class FbFrameInfo
{
    public float t;
    public string file;
}

[Serializable]
public class FbVideoMeta
{
    public int day;
    public int width;
    public int height;
    public float audioStart;
    public float showStart;
    public float showEnd;
    public string reason;
    public List<FbFrameInfo> frames = new List<FbFrameInfo>();
}

[Serializable]
public class FbPerfRun
{
    public int day;
    public string kind;
    public float startMs;
    public float lastLoadMs;
    public int syncLoads;
    public int prefetchHits;
    public string finishReason;
    public float duration;
    public int frames;
    public float avgMs, p50Ms, p95Ms, p99Ms, maxMs, fpsAvg;
    public int long33, long50;
    public float allocAvg, allocP95;
    public long memBefore, memPeak, memAfterShow, memAfterUnload;
    public long wsBefore, wsPeak, wsAfterShow;
    public int gc0Delta, gc1Delta, gc2Delta;
    public int maxLiveTex, liveTexAfter, artAfterShow, artAfterUnload;
    public float cpuAvgMs, cpuP95Ms, gpuAvgMs, gpuP95Ms;
    public int cpuSamples;
}

[Serializable]
public class FbPerfReport
{
    public List<FbPerfRun> runs = new List<FbPerfRun>();
}

public class FlashbackR6Harness : MonoBehaviour
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private string scenario;
    private string outDir;
    private int videoDay = 4;
    private int videoW = 1920, videoH = 1080;
    private string frameDir;
    private string scenarioArg;

    private readonly List<FbCheck> checks = new List<FbCheck>();
    private readonly List<string> info = new List<string>();
    private readonly List<string> captured = new List<string>();
    private readonly FbPerfReport perfReport = new FbPerfReport();
    private int pass, fail;
    private float startAt;
    private bool finished;

    private bool videoActive;
    private float videoShowStart = -1f;
    private float videoNextT;
    private readonly List<FbFrameInfo> videoFrames = new List<FbFrameInfo>();
    private FbVideoMeta videoMeta;

    public void Init(string scen, string outPath, string vDay, string w, string h)
    {
        scenario = scen;
        outDir = Path.IsPathRooted(outPath) ? outPath : Path.GetFullPath(Path.Combine(Application.dataPath, "..", outPath));
        int v;
        if (!string.IsNullOrEmpty(vDay) && int.TryParse(vDay, out v)) videoDay = v;
        if (!string.IsNullOrEmpty(w) && int.TryParse(w, out v)) videoW = v;
        if (!string.IsNullOrEmpty(h) && int.TryParse(h, out v)) videoH = v;
        frameDir = Path.Combine(outDir, "frames");
    }

    private void Start()
    {
        Application.runInBackground = true;
        FlashbackR6Player.BackgroundPauseEnabled = false;
        Directory.CreateDirectory(outDir);
        startAt = Time.realtimeSinceStartup;
        StartCoroutine(RunAll());
    }

    private void Log(string msg)
    {
        Debug.Log("[FBHarness] " + msg);
    }

    private void Check(string name, bool ok, string detail = "")
    {
        checks.Add(new FbCheck { name = name, ok = ok, detail = detail ?? "" });
        if (ok) pass++; else fail++;
        Log("CHECK " + name + " " + (ok ? "OK" : "FAIL") + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
    }

    private IEnumerator RunAll()
    {
        yield return null;
        Log("init scenario=" + scenario + " out=" + outDir + " screen=" + Screen.width + "x" + Screen.height +
            " save=" + SaveManager.GetSaveFilePath() + " iso=" + SaveManager.IsIsolated + " timeScale=" + Time.timeScale);
        IEnumerator body = null;
        switch (scenario)
        {
            case "segments": body = RunSegments(); break;
            case "daycycle": body = RunDayCycle(); break;
            case "stills": body = RunStills(); break;
            case "video": body = RunVideo(); break;
            case "perf": body = RunPerf(); break;
            case "exitreload_a": body = RunExitReloadA(); break;
            case "exitreload_b": body = RunExitReloadB(); break;
            case "smoke": body = RunSmoke(); break;
            default: Check("unknown scenario " + scenario, false); break;
        }
        if (body != null)
        {
            while (true)
            {
                bool moved = false;
                object cur = null;
                Exception err = null;
                try
                {
                    moved = body.MoveNext();
                    if (moved) cur = body.Current;
                }
                catch (Exception e) { err = e; }
                if (err != null)
                {
                    Check("exception " + err.GetType().Name, false, err.Message + " @ " + err.StackTrace);
                    break;
                }
                if (!moved) break;
                yield return cur;
            }
        }
        if (!finished) Finish();
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        if (scenario == "perf")
        {
            try { File.WriteAllText(Path.Combine(outDir, "perf.json"), JsonUtility.ToJson(perfReport, true)); } catch { }
        }
        WriteReport();
        Log("RESULT pass=" + pass + " fail=" + fail + " elapsed=" + (Time.realtimeSinceStartup - startAt).ToString("0.0", Inv));
        if (Application.isPlaying) StartCoroutine(QuitSoon());
    }

    private IEnumerator QuitSoon()
    {
        yield return new WaitForSecondsRealtime(0.35f);
        Application.Quit(fail > 0 ? 1 : 0);
    }

    private void WriteReport()
    {
        var r = new FbHarnessReport { scenario = scenario, pass = pass, fail = fail, elapsed = Time.realtimeSinceStartup - startAt };
        r.checks.AddRange(checks);
        r.info.AddRange(info);
        r.captured.AddRange(captured);
        try
        {
            File.WriteAllText(Path.Combine(outDir, "result_" + scenario + ".json"), JsonUtility.ToJson(r, true));
        }
        catch (Exception e) { Debug.LogWarning("[FBHarness] write report: " + e.Message); }
    }

    private IEnumerator WaitReal(float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until) yield return null;
    }

    private IEnumerator WaitUntil(Func<bool> cond, float timeout)
    {
        float until = Time.realtimeSinceStartup + timeout;
        while (Time.realtimeSinceStartup < until)
        {
            if (cond()) yield break;
            yield return null;
        }
    }

    private IEnumerator WaitShowEnd(float timeout)
    {
        yield return WaitUntil(() => !FlashbackR6Runtime.IsShowing, timeout);
    }

    private IEnumerator WaitLocal(FlashbackR6Player p, int shotIdx, float local, float timeout = 25f)
    {
        float until = Time.realtimeSinceStartup + timeout;
        while (Time.realtimeSinceStartup < until)
        {
            if (!FlashbackR6Runtime.IsShowing || p == null || p.Session == null) yield break;
            if (p.Session.shotIndex != shotIdx) yield break;
            if (p.Session.shotLocal >= local) yield break;
            yield return null;
        }
    }

    private IEnumerator EnsureSampleScene()
    {
        if (SceneManager.GetActiveScene().name != "SampleScene")
        {
            GameManager.DayDurationOverride = 9999;
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
        }
        float until = Time.realtimeSinceStartup + 30f;
        while (Time.realtimeSinceStartup < until)
        {
            var gm = GameManager.Instance;
            if (SceneManager.GetActiveScene().name == "SampleScene" && gm != null && gm.CurrentState == GameState.Normal) break;
            yield return null;
        }
        yield return null;
    }

    // ------------------------------------------------------------------ capture

    private void CaptureViewTo(int w, int h, string fullPath, int quality)
    {
        FlashbackR6Player p = FlashbackR6Runtime.Player;
        if (p == null || !p.Showing || p.View == null || p.View.Cam == null)
        {
            Log("capture skipped (not showing): " + fullPath);
            return;
        }
        FlashbackR6View v = p.View;
        Camera cam = v.Cam;
        FlashbackR6Shot shot = p.Plan.shots[p.Session.shotIndex];
        FlashbackShotLook look = FlashbackR6Data.LookFor(shot.file);
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.aspect = (float)w / h;
        v.RefreshLayout(1846f / 852f, look.slot, true);
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply(false, false);
        byte[] bytes = ImageConversion.EncodeToJPG(tex, quality);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
        File.WriteAllBytes(fullPath, bytes);
        cam.targetTexture = null;
        cam.ResetAspect();
        RenderTexture.active = prevActive;
        RenderTexture.ReleaseTemporary(rt);
        UnityEngine.Object.Destroy(tex);
        v.RefreshLayout(1846f / 852f, look.slot, true);
    }

    private IEnumerator ScreenShot(string relPath)
    {
        string full = Path.Combine(outDir, relPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        if (File.Exists(full)) File.Delete(full);
        ScreenCapture.CaptureScreenshot(full);
        yield return new WaitForEndOfFrame();
        float sw = Time.realtimeSinceStartup;
        while (!File.Exists(full) && Time.realtimeSinceStartup - sw < 2.5f) yield return null;
        if (File.Exists(full) && !captured.Contains(relPath)) captured.Add(relPath);
    }

    private void CaptureShot(int w, int h, string relPath, int quality = 92)
    {
        string full = Path.Combine(outDir, relPath);
        CaptureViewTo(w, h, full, quality);
        if (File.Exists(full) && !captured.Contains(relPath)) captured.Add(relPath);
    }

    private static int CountArtTextures()
    {
        int n = 0;
        foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>())
        {
            if (t == null) continue;
            string name = t.name ?? "";
            if (name.StartsWith("D04_") || name.StartsWith("D06_") || name.StartsWith("D08_")) n++;
        }
        return n;
    }

    private void LateUpdate()
    {
        if (!videoActive || !FlashbackR6Runtime.IsShowing) return;
        float now = Time.realtimeSinceStartup;
        if (videoShowStart < 0f) return;
        float t = now - videoShowStart;
        if (t < videoNextT) return;
        string fn = "f_" + videoFrames.Count.ToString("00000") + ".jpg";
        string full = Path.Combine(frameDir, fn);
        CaptureViewTo(videoW, videoH, full, 88);
        if (File.Exists(full))
        {
            videoFrames.Add(new FbFrameInfo { t = t, file = fn });
            videoNextT = t + 1f / 30f;
            if (now - videoShowStart - videoNextT > 0.25f) videoNextT = t + 1f / 30f;
        }
    }

    // ------------------------------------------------------------------ smoke

    private IEnumerator RunSmoke()
    {
        yield return WaitReal(0.5f);
        int cb = 0;
        var opts = new FlashbackR6Options { injectInput = true, startShot = 2 };
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, opts, r => cb++);
        Check("smoke_start", started);
        var p = FlashbackR6Runtime.Player;
        yield return WaitReal(1.2f);
        Check("smoke_showing", p != null && p.Showing && p.Session.shotIndex == 2, p != null ? p.DebugState() : "null");
        CaptureShot(1920, 1080, "smoke_1920.jpg");
        p.DebugRequestSkip();
        yield return WaitShowEnd(3f);
        Check("smoke_skipped", cb == 1 && p.Session.finishCount == 1 && !FlashbackR6Runtime.IsShowing);
        Check("smoke_timescale", Mathf.Approximately(Time.timeScale, 1f), "ts=" + Time.timeScale);
        yield return null; yield return null;
        Check("smoke_art_released", CountArtTextures() == 0, "art=" + CountArtTextures());
    }

    // ------------------------------------------------------------------ segments

    private IEnumerator RunSegments()
    {
        yield return WaitReal(0.4f);
        Check("seg_audio_manager", AudioManager.Instance != null);
        yield return SegDay4Full();
        yield return SegSkipCancelAndSkip();
        yield return SegRapidTapsPauseBackground();
        yield return SegDuplicateTrigger();
        yield return SegMissingArtMid();
        yield return SegMissingArtStart();
        yield return SegMissingAudio();
        yield return SegFxOffReduceMotion();
        yield return SegMissingAudioDay4();
        yield return SegDayInteractions(6, "D06_03", "D06_01");
        yield return SegDayInteractions(8, "D08_03", "D08_01");
    }

    private IEnumerator SegMissingAudioDay4()
    {
        int cb = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        var opts = new FlashbackR6Options { injectInput = true, startShot = 2, simMissingAudio = "all" };
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, opts, r => { cb++; reason = r; });
        Check("seg_d4_missa_start", started);
        if (!started) yield break;
        var p = FlashbackR6Runtime.Player;
        yield return WaitShowEnd(10f);
        Check("seg_d4_missa_completes", cb == 1 && reason == FlashbackFinishReason.Completed && p.Session.finishCount == 1,
            "reason=" + reason);
        Check("seg_d4_missa_logged", p.AudioEngine.MissingClips.Count > 0, "missing=" + p.AudioEngine.MissingClips.Count);
        Check("seg_d4_missa_restored", Mathf.Approximately(Time.timeScale, 1f) && p.LiveTextureCount == 0);
    }

    private IEnumerator SegDayInteractions(int day, string midMissing, string firstStem)
    {
        string pfx = "seg_d" + day + "_";
        int lastShot = day == 6 ? 3 : 4;
        int cb = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        bool started = FlashbackR6Runtime.DebugStartShowcase(day, new FlashbackR6Options { injectInput = true }, r => { cb++; reason = r; });
        Check(pfx + "skip_start", started);
        if (started)
        {
            var p = FlashbackR6Runtime.Player;
            yield return WaitReal(0.3f);
            Vector2 skip = p.DebugSkipCenter();
            p.DebugPointerDown(9, skip);
            yield return WaitReal(0.45f);
            Check(pfx + "skip_holding", p.Session.skipHolding && p.Session.skipProgress > 0.4f && p.Session.skipProgress < 0.75f,
                "progress=" + p.Session.skipProgress.ToString("0.00", Inv));
            p.DebugPointerUp(9, skip, false);
            yield return WaitReal(0.15f);
            Check(pfx + "skip_cancel", !p.Session.skipHolding && p.Session.skipProgress == 0f && p.Showing && cb == 0);
            p.DebugPointerDown(9, skip);
            yield return WaitShowEnd(2.5f);
            Check(pfx + "skip_done", cb == 1 && reason == FlashbackFinishReason.Skipped && p.Session.finishCount == 1,
                "cb=" + cb + " reason=" + reason + " fc=" + p.Session.finishCount);
            p.DebugPointerUp(9, skip, false);
            yield return WaitReal(0.2f);
            Check(pfx + "skip_single_cb", cb == 1 && p.Session.finishCount == 1 && Mathf.Approximately(Time.timeScale, 1f));
        }
        cb = 0; reason = FlashbackFinishReason.None;
        started = FlashbackR6Runtime.DebugStartShowcase(day, new FlashbackR6Options { injectInput = true }, r => { cb++; reason = r; });
        Check(pfx + "tap_start", started);
        if (started)
        {
            var p = FlashbackR6Runtime.Player;
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.42f);
            yield return WaitReal(0.25f);
            for (int i = 0; i < 5; i++)
            {
                p.DebugPointerDown(3, center);
                yield return WaitReal(0.04f);
                p.DebugPointerUp(3, center, false);
                yield return WaitReal(0.03f);
            }
            Check(pfx + "rapid_taps_paused", p.Session.tapToggles == 5 && p.Session.paused && p.Showing && cb == 0,
                "taps=" + p.Session.tapToggles + " paused=" + p.Session.paused);
            float e0 = p.Session.elapsed;
            yield return WaitReal(0.35f);
            Check(pfx + "pause_freezes", Mathf.Abs(p.Session.elapsed - e0) < 0.03f, "delta=" + (p.Session.elapsed - e0).ToString("0.000", Inv));
            p.DebugBackground(true);
            yield return WaitReal(0.12f);
            p.DebugBackground(false);
            yield return WaitReal(0.25f);
            Check(pfx + "background_stays_paused", p.Session.paused && p.Session.pausedByBackground && Mathf.Abs(p.Session.elapsed - e0) < 0.03f);
            p.DebugPointerDown(3, center);
            yield return WaitReal(0.05f);
            p.DebugPointerUp(3, center, false);
            yield return WaitReal(0.35f);
            Check(pfx + "tap_resumes", !p.Session.paused && p.Session.elapsed > e0 + 0.2f, "delta=" + (p.Session.elapsed - e0).ToString("0.00", Inv));
            p.DebugRequestSkip();
            yield return WaitShowEnd(2.5f);
            Check(pfx + "tap_finish_once", cb == 1 && reason == FlashbackFinishReason.Skipped && p.Session.finishCount == 1);
        }
        cb = 0;
        started = FlashbackR6Runtime.DebugStartShowcase(day, new FlashbackR6Options { injectInput = true, startShot = 0 }, r => cb++);
        Check(pfx + "dup_start", started);
        if (started)
        {
            var p = FlashbackR6Runtime.Player;
            yield return WaitReal(0.2f);
            int dup0 = FlashbackR6Runtime.DuplicateIgnored;
            bool again = FlashbackR6Runtime.TryShow(day, null);
            Check(pfx + "dup_ignored", !again && FlashbackR6Runtime.DuplicateIgnored == dup0 + 1 && p.Showing && p.Session.finishCount == 0);
            p.DebugRequestSkip();
            yield return WaitShowEnd(2.5f);
            Check(pfx + "dup_finish_once", cb == 1 && p.Session.finishCount == 1);
        }
        cb = 0; reason = FlashbackFinishReason.None;
        started = FlashbackR6Runtime.DebugStartShowcase(day, new FlashbackR6Options { injectInput = true, startShot = 1, simMissingArt = midMissing }, r => { cb++; reason = r; });
        Check(pfx + "missart_mid_start", started);
        if (started)
        {
            var p = FlashbackR6Runtime.Player;
            yield return WaitShowEnd(10f);
            Check(pfx + "missart_mid_fallback", cb == 1 && reason == FlashbackFinishReason.Fallback && p.Session.finishCount == 1 && p.LastMissingArt == midMissing,
                "reason=" + reason + " missing=" + p.LastMissingArt);
            Check(pfx + "missart_mid_restored", Mathf.Approximately(Time.timeScale, 1f) && p.LiveTextureCount == 0);
            yield return null; yield return null;
            Check(pfx + "missart_mid_unloaded", CountArtTextures() == 0, "art=" + CountArtTextures());
        }
        var mopts = new FlashbackR6Options { injectInput = true, simMissingArt = firstStem };
        int mcb = 0;
        bool mstarted = FlashbackR6Runtime.DebugStartShowcase(day, mopts, r => mcb++);
        yield return null;
        Check(pfx + "missart_start_nostart", !mstarted && mcb == 0 && !FlashbackR6Runtime.IsShowing && FlashbackR6Runtime.LastFellBack
            && Mathf.Approximately(Time.timeScale, 1f), "reason=" + FlashbackR6Runtime.LastFallbackReason);
        cb = 0; reason = FlashbackFinishReason.None;
        started = FlashbackR6Runtime.DebugStartShowcase(day, new FlashbackR6Options { injectInput = true, startShot = lastShot, simMissingAudio = "all" }, r => { cb++; reason = r; });
        Check(pfx + "missa_start", started);
        if (started)
        {
            var p = FlashbackR6Runtime.Player;
            yield return WaitShowEnd(day == 6 ? 9f : 7f);
            Check(pfx + "missa_completes", cb == 1 && reason == FlashbackFinishReason.Completed && p.Session.finishCount == 1 && p.AudioEngine.MissingClips.Count > 0,
                "reason=" + reason + " missing=" + p.AudioEngine.MissingClips.Count);
            Check(pfx + "missa_restored", Mathf.Approximately(Time.timeScale, 1f) && p.LiveTextureCount == 0);
        }
        cb = 0; reason = FlashbackFinishReason.None;
        started = FlashbackR6Runtime.DebugStartShowcase(day, new FlashbackR6Options
        {
            injectInput = true, startShot = lastShot, reduceMotion = true,
            fxZoom = false, fxLight = false, fxParticles = false, fxDissolve = false
        }, r => { cb++; reason = r; });
        Check(pfx + "fxoff_start", started);
        if (started)
        {
            var p = FlashbackR6Runtime.Player;
            yield return WaitReal(0.4f);
            p.DebugRequestSkip();
            yield return WaitShowEnd(2.5f);
            Check(pfx + "fxoff_done", cb == 1 && reason == FlashbackFinishReason.Skipped && p.ErrorLog.Count == 0 && Mathf.Approximately(Time.timeScale, 1f),
                "reason=" + reason + " errors=" + p.ErrorLog.Count);
        }
        yield return WaitReal(0.2f);
        Check(pfx + "art_released", CountArtTextures() == 0 && (FlashbackR6Runtime.Player == null || FlashbackR6Runtime.Player.LiveTextureCount == 0));
    }

    private IEnumerator SegDay4Full()
    {
        int finishesBefore = FlashbackR6Runtime.ShowFinishes;
        int cb = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, new FlashbackR6Options { injectInput = true }, r => { cb++; reason = r; });
        Check("seg_d4_start", started);
        if (!started) yield break;
        var p = FlashbackR6Runtime.Player;
        Check("seg_d4_timescale_zero", Mathf.Approximately(Time.timeScale, 0f), "ts=" + Time.timeScale);
        yield return WaitReal(0.55f);
        Check("seg_d4_duck", AudioManager.Instance != null && AudioManager.Instance.FlashbackDuckFactor < 0.6f,
            "duck=" + (AudioManager.Instance != null ? AudioManager.Instance.FlashbackDuckFactor : -1));
        Check("seg_d4_audio_loaded", p.AudioEngine.LoadedPaths.Count >= 2, "loaded=" + p.AudioEngine.LoadedPaths.Count);
        bool line1 = false, line2 = false;
        float until = Time.realtimeSinceStartup + 20f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until)
        {
            FlashbackR6Line line = p.Session.ActiveLine();
            if (line != null && line.text == "不许偷看！") line1 = true;
            if (line != null && line.text == "等到那一天……我再告诉你。") line2 = true;
            yield return null;
        }
        Check("seg_d4_lines", line1 && line2, "l1=" + line1 + " l2=" + line2);
        Check("seg_d4_completed", cb == 1 && reason == FlashbackFinishReason.Completed && p.Session.finishCount == 1,
            "cb=" + cb + " reason=" + reason + " fc=" + p.Session.finishCount);
        Check("seg_d4_finish_counter", FlashbackR6Runtime.ShowFinishes == finishesBefore + 1);
        Check("seg_d4_timescale_restored", Mathf.Approximately(Time.timeScale, 1f), "ts=" + Time.timeScale);
        Check("seg_d4_duck_restored", AudioManager.Instance == null || AudioManager.Instance.FlashbackDuckFactor > 0.999f,
            "duck=" + (AudioManager.Instance != null ? AudioManager.Instance.FlashbackDuckFactor : -1));
        Check("seg_d4_cues", p.CueLog.Count == 3, string.Join(";", p.CueLog.ToArray()));
        Check("seg_d4_prefetch", p.PrefetchHits >= 2 && p.SyncLoads == 1, "prefetch=" + p.PrefetchHits + " sync=" + p.SyncLoads);
        Check("seg_d4_missing_none", p.AudioEngine.MissingClips.Count == 0 && p.ErrorLog.Count == 0, p.AudioEngine.DebugSummary());
        Check("seg_d4_textures_released", p.LiveTextureCount == 0, "live=" + p.LiveTextureCount);
        yield return null; yield return null;
        Check("seg_d4_art_unloaded", CountArtTextures() == 0, "art=" + CountArtTextures());
        info.Add("day4_full " + string.Join(" | ", p.ShotLoadLog.ToArray()));
    }

    private IEnumerator SegSkipCancelAndSkip()
    {
        int cb = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, new FlashbackR6Options { injectInput = true, startShot = 2 }, r => { cb++; reason = r; });
        Check("seg_skip_start", started);
        if (!started) yield break;
        var p = FlashbackR6Runtime.Player;
        yield return WaitReal(0.3f);
        Vector2 skip = p.DebugSkipCenter();
        Check("seg_skip_rect", skip.x > 0f && skip.y > 0f && skip.x < Screen.width, "skip=" + skip.ToString("0") + " screen=" + Screen.width + "x" + Screen.height);
        p.DebugPointerDown(9, skip);
        yield return WaitReal(0.45f);
        Check("seg_skip_holding", p.Session.skipHolding && p.Session.skipProgress > 0.4f && p.Session.skipProgress < 0.75f,
            "progress=" + p.Session.skipProgress.ToString("0.00", Inv));
        p.DebugPointerUp(9, skip, false);
        yield return WaitReal(0.12f);
        Check("seg_skip_release_cancels", !p.Session.skipHolding && p.Session.skipProgress == 0f && p.Showing && cb == 0,
            "progress=" + p.Session.skipProgress.ToString("0.00", Inv));
        yield return WaitReal(0.35f);
        Check("seg_skip_no_progress_after_release", p.Session.skipProgress == 0f && p.Showing);
        p.DebugPointerDown(9, skip);
        yield return WaitShowEnd(2.5f);
        Check("seg_skip_hold_finishes", cb == 1 && reason == FlashbackFinishReason.Skipped && p.Session.finishCount == 1,
            "cb=" + cb + " reason=" + reason + " fc=" + p.Session.finishCount);
        p.DebugPointerUp(9, skip, false);
        yield return WaitReal(0.25f);
        Check("seg_skip_single_callback", cb == 1 && p.Session.finishCount == 1);
        Check("seg_skip_restored", Mathf.Approximately(Time.timeScale, 1f));
    }

    private IEnumerator SegRapidTapsPauseBackground()
    {
        int cb = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, new FlashbackR6Options { injectInput = true, startShot = 2 }, r => { cb++; reason = r; });
        Check("seg_tap_start", started);
        if (!started) yield break;
        var p = FlashbackR6Runtime.Player;
        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.42f);
        yield return WaitReal(0.25f);
        for (int i = 0; i < 5; i++)
        {
            p.DebugPointerDown(3, center);
            yield return WaitReal(0.04f);
            p.DebugPointerUp(3, center, false);
            yield return WaitReal(0.03f);
        }
        Check("seg_rapid_taps", p.Session.tapToggles == 5 && p.Session.paused && p.Showing && cb == 0,
            "taps=" + p.Session.tapToggles + " paused=" + p.Session.paused);
        float e0 = p.Session.elapsed;
        yield return WaitReal(0.4f);
        Check("seg_pause_freezes_clock", Mathf.Abs(p.Session.elapsed - e0) < 0.03f, "e0=" + e0.ToString("0.00", Inv) + " now=" + p.Session.elapsed.ToString("0.00", Inv));
        p.DebugBackground(true);
        yield return WaitReal(0.15f);
        Check("seg_background_pauses", p.Session.pausedByBackground && p.Session.paused);
        p.DebugBackground(false);
        yield return WaitReal(0.3f);
        Check("seg_foreground_stays_paused", p.Session.paused && Mathf.Abs(p.Session.elapsed - e0) < 0.03f);
        p.DebugPointerDown(3, center);
        yield return WaitReal(0.05f);
        p.DebugPointerUp(3, center, false);
        yield return WaitReal(0.12f);
        Check("seg_tap_resumes", !p.Session.paused && !p.Session.pausedByBackground);
        yield return WaitReal(0.35f);
        Check("seg_resume_clock_runs", p.Session.elapsed > e0 + 0.25f, "delta=" + (p.Session.elapsed - e0).ToString("0.00", Inv));
        p.DebugRequestSkip();
        yield return WaitShowEnd(2.5f);
        Check("seg_tap_finish_once", cb == 1 && reason == FlashbackFinishReason.Skipped && p.Session.finishCount == 1);
    }

    private IEnumerator SegDuplicateTrigger()
    {
        int cb = 0;
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, new FlashbackR6Options { injectInput = true, startShot = 2 }, r => cb++);
        Check("seg_dup_start", started);
        if (!started) yield break;
        var p = FlashbackR6Runtime.Player;
        yield return WaitReal(0.2f);
        int dup0 = FlashbackR6Runtime.DuplicateIgnored;
        bool again = FlashbackR6Runtime.TryShow(4, null);
        yield return null;
        Check("seg_dup_ignored", !again && FlashbackR6Runtime.DuplicateIgnored == dup0 + 1 && p.Showing && p.Session.finishCount == 0,
            "dup=" + FlashbackR6Runtime.DuplicateIgnored);
        yield return WaitReal(0.25f);
        p.DebugRequestSkip();
        yield return WaitShowEnd(2.5f);
        Check("seg_dup_finish_once", cb == 1 && p.Session.finishCount == 1);
    }

    private IEnumerator SegMissingArtMid()
    {
        int cb = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        var opts = new FlashbackR6Options { injectInput = true, startShot = 0, simMissingArt = "D04_02" };
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, opts, r => { cb++; reason = r; });
        Check("seg_missart_mid_start", started);
        if (!started) yield break;
        var p = FlashbackR6Runtime.Player;
        yield return WaitShowEnd(10f);
        Check("seg_missart_mid_fallback", cb == 1 && reason == FlashbackFinishReason.Fallback && p.Session.finishCount == 1,
            "cb=" + cb + " reason=" + reason);
        Check("seg_missart_mid_flag", FlashbackR6Runtime.LastFellBack && p.LastMissingArt == "D04_02", "missing=" + p.LastMissingArt);
        Check("seg_missart_mid_restored", Mathf.Approximately(Time.timeScale, 1f) && p.LiveTextureCount == 0);
        yield return null; yield return null;
        Check("seg_missart_mid_unloaded", CountArtTextures() == 0, "art=" + CountArtTextures());
    }

    private IEnumerator SegMissingArtStart()
    {
        var opts = new FlashbackR6Options { injectInput = true, simMissingArt = "D04_01" };
        int cb = 0;
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, opts, r => cb++);
        yield return null;
        Check("seg_missart_start_no_start", !started && cb == 0 && !FlashbackR6Runtime.IsShowing && FlashbackR6Runtime.LastFellBack,
            "started=" + started + " cb=" + cb + " reason=" + FlashbackR6Runtime.LastFallbackReason);
        Check("seg_missart_start_timescale", Mathf.Approximately(Time.timeScale, 1f));
    }

    private IEnumerator SegMissingAudio()
    {
        int cb = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        var opts = new FlashbackR6Options { injectInput = true, startShot = 4, simMissingAudio = "all" };
        bool started = FlashbackR6Runtime.DebugStartShowcase(8, opts, r => { cb++; reason = r; });
        Check("seg_missa_start", started);
        if (!started) yield break;
        var p = FlashbackR6Runtime.Player;
        yield return WaitShowEnd(10f);
        Check("seg_missa_completes", cb == 1 && reason == FlashbackFinishReason.Completed && p.Session.finishCount == 1,
            "cb=" + cb + " reason=" + reason);
        Check("seg_missa_logged", p.AudioEngine.MissingClips.Count > 0, "missing=" + string.Join(",", p.AudioEngine.MissingClips.ToArray()));
        Check("seg_missa_restored", Mathf.Approximately(Time.timeScale, 1f) && p.LiveTextureCount == 0);
    }

    private IEnumerator SegFxOffReduceMotion()
    {
        int cb = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        var opts = new FlashbackR6Options
        {
            injectInput = true, startShot = 2, reduceMotion = true,
            fxZoom = false, fxLight = false, fxParticles = false, fxDissolve = false
        };
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, opts, r => { cb++; reason = r; });
        Check("seg_fxoff_start", started);
        if (!started) yield break;
        var p = FlashbackR6Runtime.Player;
        yield return WaitReal(0.5f);
        p.DebugRequestSkip();
        yield return WaitShowEnd(2.5f);
        Check("seg_fxoff_finish", cb == 1 && reason == FlashbackFinishReason.Skipped && p.ErrorLog.Count == 0,
            "reason=" + reason + " errors=" + p.ErrorLog.Count);
        Check("seg_fxoff_restored", Mathf.Approximately(Time.timeScale, 1f));
    }

    // ------------------------------------------------------------------ daycycle (real trigger)

    private IEnumerator RunDayCycle()
    {
        yield return EnsureSampleScene();
        GameManager gm = GameManager.Instance;
        Check("daycycle_scene", gm != null && SceneManager.GetActiveScene().name == "SampleScene", "scene=" + SceneManager.GetActiveScene().name);
        if (gm == null) yield break;
        Check("daycycle_isolated", SaveManager.IsIsolated, "path=" + SaveManager.GetSaveFilePath());
        yield return WaitReal(0.8f);
        int[] days = { 4, 6, 8 };
        float[] timeouts = { 24f, 32f, 38f };
        Check("daycycle_initial_normal", gm.CurrentState == GameState.Normal, "state=" + gm.CurrentState + " day=" + gm.day);
        for (int di = 0; di < days.Length; di++)
        {
            int target = days[di];
            yield return WaitUntil(() => gm.CurrentState == GameState.Normal, 8f);
            // 正式触发：day 4/6/8 的闪回在该日结束时播放
            gm.day = target;
            int m0 = gm.money, g0 = gm.goods;
            gm.SkipCurrentDay();
            yield return WaitUntil(() => FlashbackR6Runtime.IsShowing && FlashbackR6Runtime.Player != null
                && FlashbackR6Runtime.Player.Plan != null && FlashbackR6Runtime.Player.Plan.day == target, 12f);
            bool showing = FlashbackR6Runtime.IsShowing && FlashbackR6Runtime.Player.Plan.day == target;
            Check("daycycle_d" + target + "_started", showing, "day=" + gm.day + " state=" + gm.CurrentState);
            if (!showing) continue;
            FlashbackR6Player p = FlashbackR6Runtime.Player;
            Check("daycycle_d" + target + "_transitioning", gm.CurrentState == GameState.Transitioning, "state=" + gm.CurrentState);
            Check("daycycle_d" + target + "_timescale_zero", Mathf.Approximately(Time.timeScale, 0f), "ts=" + Time.timeScale);
            Check("daycycle_d" + target + "_duck", AudioManager.Instance != null && AudioManager.Instance.FlashbackDuckFactor < 0.6f,
                "duck=" + (AudioManager.Instance != null ? AudioManager.Instance.FlashbackDuckFactor : -1));
            Check("daycycle_d" + target + "_day_held", gm.day == target, "day=" + gm.day);
            Check("daycycle_d" + target + "_world_hidden", gm.worldRoot != null && !gm.worldRoot.gameObject.activeSelf);
            int dup0 = FlashbackR6Runtime.DuplicateIgnored;
            bool dup = FlashbackR6Runtime.TryShow(target, null);
            Check("daycycle_d" + target + "_duplicate_ignored", !dup && FlashbackR6Runtime.DuplicateIgnored == dup0 + 1 && p.Session.finishCount == 0);
            yield return WaitReal(1.15f);
            Check("daycycle_d" + target + "_camera_enabled", p.View != null && p.View.Cam != null && p.View.Cam.enabled);
            CaptureShot(1920, 1080, "daycycle/day" + target + "_trigger_t" + p.Session.elapsed.ToString("0.0", Inv) + "s.jpg", 92);
            yield return ScreenShot("daycycle/day" + target + "_screen.png");
            Check("daycycle_d" + target + "_screen_captured", File.Exists(Path.Combine(outDir, "daycycle/day" + target + "_screen.png")));
            yield return WaitUntil(() => !FlashbackR6Runtime.IsShowing, timeouts[di]);
            Check("daycycle_d" + target + "_completed", !FlashbackR6Runtime.IsShowing && p.LastFinishReason == FlashbackFinishReason.Completed && p.Session.finishCount == 1,
                "reason=" + p.LastFinishReason + " elapsed=" + p.Session.elapsed.ToString("0.00", Inv));
            yield return WaitUntil(() => gm.day == target + 1 && gm.CurrentState == GameState.Normal, 10f);
            Check("daycycle_d" + target + "_day_advanced", gm.day == target + 1 && gm.CurrentState == GameState.Normal, "day=" + gm.day + " state=" + gm.CurrentState);
            Check("daycycle_d" + target + "_funds_date", gm.money == m0 && gm.goods == g0, "money=" + gm.money + "/" + m0 + " goods=" + gm.goods + "/" + g0);
            Check("daycycle_d" + target + "_restored", Mathf.Approximately(Time.timeScale, 1f) && (AudioManager.Instance == null || AudioManager.Instance.FlashbackDuckFactor > 0.999f),
                "ts=" + Time.timeScale + " duck=" + (AudioManager.Instance != null ? AudioManager.Instance.FlashbackDuckFactor : -1));
            Check("daycycle_d" + target + "_world_shown", gm.worldRoot != null && gm.worldRoot.gameObject.activeSelf);
            yield return WaitReal(0.5f);
            string saveText = "";
            try { if (File.Exists(SaveManager.GetSaveFilePath())) saveText = File.ReadAllText(SaveManager.GetSaveFilePath()); } catch { }
            bool daySaved = saveText.Contains("\"day\": " + (target + 1)) || saveText.Contains("\"day\":" + (target + 1));
            Check("daycycle_d" + target + "_saved", daySaved, "len=" + saveText.Length);
            info.Add("daycycle_" + target + " cueLog=" + string.Join(";", p.CueLog.ToArray()) + " shotLog=" + string.Join(";", p.ShotLog.ToArray()));
            yield return WaitReal(0.3f);
        }
        Check("daycycle_no_art_left", CountArtTextures() == 0, "art=" + CountArtTextures());
    }

    // ------------------------------------------------------------------ stills

    private IEnumerator RunStills()
    {
        yield return WaitReal(0.4f);
        int[][] aspects =
        {
            new[] { 1920, 1080 }, new[] { 2340, 1080 }, new[] { 2400, 1080 }, new[] { 2560, 1080 }, new[] { 1440, 1080 }
        };
        int[] days = { 4, 6, 8 };
        foreach (int day in days)
        {
            FlashbackR6DayPlan plan;
            if (!FlashbackR6Data.TryLoadDay(day, out plan)) { Check("stills_plan_" + day, false); continue; }
            for (int i = 0; i < plan.shots.Length; i++)
            {
                FlashbackR6Shot shot = plan.shots[i];
                string stem = FlashbackR6Data.ArtStem(shot.file);
                bool dialogue = FlashbackR6Data.IsDialogueShot(shot.file);
                float local = dialogue && shot.lines != null && shot.lines.Length > 0
                    ? shot.lines[shot.lines.Length - 1].begin + 0.55f
                    : Mathf.Min(shot.seconds * 0.55f, 2.2f);
                int cb = 0;
                bool started = FlashbackR6Runtime.DebugStartShowcase(day, new FlashbackR6Options { injectInput = true, startShot = i }, r => cb++);
                Check("still_start_" + stem, started);
                if (!started) continue;
                FlashbackR6Player p = FlashbackR6Runtime.Player;
                yield return WaitLocal(p, i, local);
                bool onPoint = FlashbackR6Runtime.IsShowing && p.Session.shotIndex == i;
                Check("still_point_" + stem, onPoint, "local=" + p.Session.shotLocal.ToString("0.00", Inv));
                if (onPoint)
                {
                    foreach (int[] a in aspects)
                        CaptureShot(a[0], a[1], "stills/" + stem + "_" + a[0] + "x" + a[1] + ".jpg", 92);
                    if (dialogue)
                    {
                        MobileUIR5.R5SafeArea.TestOverride = new Rect(0.03f, 0.02f, 0.94f, 0.94f);
                        CaptureShot(2340, 1080, "stills/safe_" + stem + "_2340x1080.jpg", 92);
                        MobileUIR5.R5SafeArea.TestOverride = null;
                    }
                }
                p.DebugRequestSkip();
                yield return WaitShowEnd(3f);
                Check("still_done_" + stem, cb == 1 && p.Session.finishCount == 1);
                yield return WaitReal(0.08f);
            }
        }
        yield return FxShot(4, 2, 3.15f, "D04_03");
        yield return FxShot(6, 3, 4.25f, "D06_04");
        yield return FxShot(8, 2, 1.2f, "D08_03");
        yield return FxShot(8, 3, 2.0f, "D08_04");
        yield return FxDissolvePair();
        yield return null; yield return null;
        Check("stills_art_released", CountArtTextures() == 0, "art=" + CountArtTextures());
    }

    private IEnumerator FxShot(int day, int shotIdx, float local, string tag)
    {
        int cb = 0;
        bool started = FlashbackR6Runtime.DebugStartShowcase(day, new FlashbackR6Options { injectInput = true, startShot = shotIdx }, r => cb++);
        Check("fx_start_" + tag, started);
        if (!started) yield break;
        FlashbackR6Player p = FlashbackR6Runtime.Player;
        yield return WaitLocal(p, shotIdx, local);
        p.DebugSetPaused(true);
        p.DebugSetHidePause(true);
        yield return null; yield return null;
        CaptureShot(1920, 1080, "fx/" + tag + "_on.jpg", 92);
        p.DebugSetFx(new FlashbackR6Options { fxZoom = false });
        yield return null;
        CaptureShot(1920, 1080, "fx/" + tag + "_zoom_off.jpg", 92);
        p.DebugSetFx(new FlashbackR6Options { fxLight = false });
        yield return null;
        CaptureShot(1920, 1080, "fx/" + tag + "_light_off.jpg", 92);
        p.DebugSetFx(new FlashbackR6Options { fxParticles = false });
        yield return null;
        CaptureShot(1920, 1080, "fx/" + tag + "_particles_off.jpg", 92);
        p.DebugSetFx(new FlashbackR6Options { fxZoom = false, fxLight = false, fxParticles = false, fxDissolve = false });
        yield return null;
        CaptureShot(1920, 1080, "fx/" + tag + "_all_off.jpg", 92);
        p.DebugSetFx(new FlashbackR6Options());
        p.DebugSetHidePause(false);
        p.DebugSetPaused(false);
        p.DebugRequestSkip();
        yield return WaitShowEnd(3f);
        Check("fx_done_" + tag, cb == 1);
    }

    private IEnumerator FxDissolvePair()
    {
        string[] modes = { "on", "off" };
        foreach (string mode in modes)
        {
            int cb = 0;
            var opts = new FlashbackR6Options { injectInput = true, startShot = 1, fxDissolve = mode == "on" };
            bool started = FlashbackR6Runtime.DebugStartShowcase(8, opts, r => cb++);
            Check("fx_dissolve_start_" + mode, started);
            if (!started) continue;
            FlashbackR6Player p = FlashbackR6Runtime.Player;
            float until = Time.realtimeSinceStartup + 12f;
            while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until
                && !(p.Session.shotIndex == 2 && p.Session.shotLocal >= 0.16f)) yield return null;
            p.DebugSetPaused(true);
            p.DebugSetHidePause(true);
            yield return null; yield return null;
            Check("fx_dissolve_point_" + mode, p.Session.shotIndex == 2 && p.Session.shotLocal < 0.4f,
                "local=" + p.Session.shotLocal.ToString("0.00", Inv));
            CaptureShot(1920, 1080, "fx/D08_dissolve_" + mode + ".jpg", 92);
            p.DebugSetHidePause(false);
            p.DebugSetPaused(false);
            p.DebugRequestSkip();
            yield return WaitShowEnd(3f);
            Check("fx_dissolve_done_" + mode, cb == 1);
        }
    }

    // ------------------------------------------------------------------ video

    private IEnumerator RunVideo()
    {
        yield return EnsureSampleScene();
        Directory.CreateDirectory(frameDir);
        yield return WaitReal(3.4f);
        FlashbackR6AudioTap.EnsureAttached();
        yield return WaitReal(0.25f);
        float audioStart = Time.realtimeSinceStartup;
        FlashbackR6AudioTap.Begin();
        yield return WaitReal(0.35f);
        var meta = new FbVideoMeta { day = videoDay, width = videoW, height = videoH, audioStart = audioStart };
        videoFrames.Clear();
        videoNextT = 0f;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        float showStart = Time.realtimeSinceStartup;
        videoShowStart = showStart;
        bool started = FlashbackR6Runtime.DebugStartShowcase(videoDay, new FlashbackR6Options { injectInput = true }, r => { reason = r; meta.reason = r.ToString(); });
        Check("video_start", started, "day=" + videoDay);
        if (!started)
        {
            FlashbackR6AudioTap.Stop();
            yield break;
        }
        videoActive = true;
        yield return WaitUntil(() => !FlashbackR6Runtime.IsShowing, 40f);
        videoActive = false;
        float showEnd = Time.realtimeSinceStartup;
        yield return WaitReal(0.3f);
        FlashbackR6AudioTap.Stop();
        string wavPath = Path.Combine(outDir, "audio.wav");
        FlashbackR6AudioTap.WriteWav(wavPath);
        meta.showStart = showStart;
        meta.showEnd = showEnd;
        meta.frames = videoFrames;
        File.WriteAllText(Path.Combine(outDir, "video_meta.json"), JsonUtility.ToJson(meta, true));
        bool okWav = File.Exists(wavPath) && new FileInfo(wavPath).Length > 40000;
        Check("video_finished", !FlashbackR6Runtime.IsShowing && reason == FlashbackFinishReason.Completed, "reason=" + reason);
        Check("video_frames", videoFrames.Count >= 300, "frames=" + videoFrames.Count + " dur=" + (showEnd - showStart).ToString("0.00", Inv));
        Check("video_audio", okWav, FlashbackR6AudioTap.Summary());
        info.Add("video day=" + videoDay + " frames=" + videoFrames.Count + " show=" + (showEnd - showStart).ToString("0.00", Inv) + "s audioStart=" + audioStart.ToString("0.000", Inv));
        yield return null; yield return null;
        Check("video_art_released", CountArtTextures() == 0, "art=" + CountArtTextures());
    }

    // ------------------------------------------------------------------ perf

    private static void Stats(List<float> raw, out float avg, out float p50, out float p95, out float p99, out float max, out int long33, out int long50)
    {
        avg = p50 = p95 = p99 = max = 0f;
        long33 = long50 = 0;
        if (raw == null || raw.Count == 0) return;
        var s = new List<float>(raw);
        s.Sort();
        double sum = 0;
        foreach (float x in raw) { sum += x; if (x > 0.0334f) long33++; if (x > 0.05f) long50++; }
        avg = (float)(sum / raw.Count) * 1000f;
        p50 = s[Mathf.Min(s.Count - 1, (int)(s.Count * 0.50f))] * 1000f;
        p95 = s[Mathf.Min(s.Count - 1, (int)(s.Count * 0.95f))] * 1000f;
        p99 = s[Mathf.Min(s.Count - 1, (int)(s.Count * 0.99f))] * 1000f;
        max = s[s.Count - 1] * 1000f;
    }

    private static long WsBytes()
    {
        // Mono 下进程工作集 API 返回 0，改记 Profiler 保留内存
        return UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
    }

    private IEnumerator RunPerfOne(int day, string kind, bool unloadFirst, bool loop)
    {
        if (unloadFirst)
        {
            yield return Resources.UnloadUnusedAssets();
            yield return null; yield return null;
        }
        long mem0 = Profiler.GetTotalAllocatedMemoryLong();
        long ws0 = WsBytes();
        int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
        var opts = new FlashbackR6Options { injectInput = true, loop = loop };
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        float t0 = Time.realtimeSinceStartup;
        bool started = FlashbackR6Runtime.DebugStartShowcase(day, opts, r => reason = r);
        float startMs = (Time.realtimeSinceStartup - t0) * 1000f;
        Check("perf_start_d" + day + "_" + kind, started);
        if (!started) yield break;
        FlashbackR6Player p = FlashbackR6Runtime.Player;
        var run = new FbPerfRun
        {
            day = day, kind = kind, startMs = startMs, lastLoadMs = p.LastLoadMs, syncLoads = p.SyncLoads,
            memBefore = mem0, wsBefore = ws0, artAfterShow = -1, artAfterUnload = -1
        };
        float showT0 = Time.realtimeSinceStartup;
        float nextMemAt = showT0 + 0.4f;
        long memPeak = mem0, wsPeak = ws0;
        int maxLive = 0;
        var dts = new List<float>();
        var allocs = new List<long>();
        var cpu = new List<float>();
        var gpu = new List<float>();
        long allocLast = GC.GetAllocatedBytesForCurrentThread();
        bool ftOn = FrameTimingManager.IsFeatureEnabled();
        FrameTiming[] ft = new FrameTiming[1];
        int loopsSeen = 0;
        long memAfterLoop = -1;
        if (loop)
        {
            // run one full loop pass then 1.5s into second pass
            while (FlashbackR6Runtime.IsShowing)
            {
                float dt = Time.unscaledDeltaTime;
                dts.Add(dt);
                if (p.LiveTextureCount > maxLive) maxLive = p.LiveTextureCount;
                float now = Time.realtimeSinceStartup;
                if (now >= nextMemAt)
                {
                    nextMemAt = now + 0.25f;
                    long m = Profiler.GetTotalAllocatedMemoryLong();
                    if (m > memPeak) memPeak = m;
                    long ws = WsBytes();
                    if (ws > wsPeak) wsPeak = ws;
                }
                if (p.Session.loops > loopsSeen)
                {
                    loopsSeen = p.Session.loops;
                    if (loopsSeen == 1) memAfterLoop = Profiler.GetTotalAllocatedMemoryLong();
                }
                if (p.Session.loops >= 1 && p.Session.shotLocal > 1.2f && p.Session.shotIndex == 0) break;
                yield return null;
            }
            p.DebugRequestSkip();
            yield return WaitShowEnd(3f);
        }
        else
        {
            while (FlashbackR6Runtime.IsShowing)
            {
                float dt = Time.unscaledDeltaTime;
                dts.Add(dt);
                long a = GC.GetAllocatedBytesForCurrentThread();
                allocs.Add(Math.Max(0, a - allocLast));
                allocLast = a;
                if (p.LiveTextureCount > maxLive) maxLive = p.LiveTextureCount;
                float now = Time.realtimeSinceStartup;
                if (now >= nextMemAt)
                {
                    nextMemAt = now + 0.25f;
                    long m = Profiler.GetTotalAllocatedMemoryLong();
                    if (m > memPeak) memPeak = m;
                    long ws = WsBytes();
                    if (ws > wsPeak) wsPeak = ws;
                }
                if (ftOn)
                {
                    FrameTimingManager.GetLatestTimings(1, ft);
                    if (ft.Length > 0 && ft[0].cpuFrameTime > 0f)
                    {
                        cpu.Add((float)ft[0].cpuFrameTime);
                        gpu.Add((float)ft[0].gpuFrameTime);
                    }
                }
                yield return null;
            }
        }
        run.duration = Time.realtimeSinceStartup - showT0;
        run.frames = dts.Count;
        Stats(dts, out run.avgMs, out run.p50Ms, out run.p95Ms, out run.p99Ms, out run.maxMs, out run.long33, out run.long50);
        run.fpsAvg = run.avgMs > 0.001f ? 1000f / run.avgMs : 0f;
        if (allocs.Count > 0)
        {
            var sa = new List<long>(allocs);
            sa.Sort();
            double sum = 0;
            for (int i = 0; i < sa.Count; i++) sum += sa[i];
            run.allocAvg = (float)(sum / sa.Count);
            run.allocP95 = sa[Mathf.Min(sa.Count - 1, (int)(sa.Count * 0.95f))];
        }
        if (cpu.Count > 0)
        {
            cpu.Sort(); gpu.Sort();
            double sc = 0, sg = 0;
            for (int i = 0; i < cpu.Count; i++) { sc += cpu[i]; sg += gpu[i]; }
            run.cpuSamples = cpu.Count;
            run.cpuAvgMs = (float)(sc / cpu.Count);
            run.cpuP95Ms = cpu[Mathf.Min(cpu.Count - 1, (int)(cpu.Count * 0.95f))];
            run.gpuAvgMs = (float)(sg / cpu.Count);
            run.gpuP95Ms = gpu[Mathf.Min(gpu.Count - 1, (int)(gpu.Count * 0.95f))];
        }
        run.memPeak = memPeak;
        run.wsPeak = wsPeak;
        run.memAfterShow = Profiler.GetTotalAllocatedMemoryLong();
        run.wsAfterShow = WsBytes();
        run.gc0Delta = GC.CollectionCount(0) - g0;
        run.gc1Delta = GC.CollectionCount(1) - g1;
        run.gc2Delta = GC.CollectionCount(2) - g2;
        run.maxLiveTex = maxLive;
        run.prefetchHits = p.PrefetchHits;
        run.syncLoads = p.SyncLoads;
        run.finishReason = (loop ? "Skipped(loop1)" : reason.ToString());
        run.liveTexAfter = p.LiveTextureCount;
        yield return null; yield return null;
        run.artAfterShow = CountArtTextures();
        yield return Resources.UnloadUnusedAssets();
        yield return null; yield return null;
        run.memAfterUnload = Profiler.GetTotalAllocatedMemoryLong();
        run.artAfterUnload = CountArtTextures();
        if (loop)
        {
            run.kind = "loop";
            info.Add("perf_loop loops=" + loopsSeen + " memAfterLoopMB=" + (memAfterLoop / 1048576.0).ToString("0.0", Inv));
            Check("perf_loop_d" + day + "_live_tex", run.maxLiveTex <= 2, "maxLive=" + run.maxLiveTex);
            Check("perf_loop_d" + day + "_release", run.liveTexAfter == 0 && run.artAfterUnload == 0, "live=" + run.liveTexAfter + " art=" + run.artAfterUnload);
        }
        else
        {
            Check("perf_" + kind + "_d" + day + "_finish", reason == FlashbackFinishReason.Completed && p.Session.finishCount == 1, "reason=" + reason);
            int maxAllowed = day == 8 ? 3 : 2;
            Check("perf_" + kind + "_d" + day + "_live_tex", run.maxLiveTex <= maxAllowed, "maxLive=" + run.maxLiveTex + " allowed=" + maxAllowed);
            Check("perf_" + kind + "_d" + day + "_release", run.liveTexAfter == 0 && run.artAfterUnload == 0, "live=" + run.liveTexAfter + " art=" + run.artAfterUnload);
        }
        perfReport.runs.Add(run);
        yield return WaitReal(0.2f);
    }

    private IEnumerator RunPerf()
    {
        yield return WaitReal(0.5f);
        info.Add("perf_env cpu=" + SystemInfo.processorType + " cores=" + SystemInfo.processorCount + " gpu=" + SystemInfo.graphicsDeviceName +
            " vramMB=" + SystemInfo.graphicsMemorySize + " ramMB=" + SystemInfo.systemMemorySize + " screen=" + Screen.width + "x" + Screen.height +
            " ft=" + FrameTimingManager.IsFeatureEnabled());
        int[] days = { 4, 6, 8 };
        foreach (int day in days)
        {
            yield return RunPerfOne(day, "cold", true, false);
            yield return RunPerfOne(day, "warm", false, false);
        }
        yield return RunPerfOne(4, "loop", false, true);
        yield return null; yield return null;
        Check("perf_art_released", CountArtTextures() == 0, "art=" + CountArtTextures());
    }

    // ------------------------------------------------------------------ exit / reload

    private IEnumerator RunExitReloadA()
    {
        yield return EnsureSampleScene();
        GameManager gm = GameManager.Instance;
        Check("exit_a_ready", gm != null && gm.CurrentState == GameState.Normal && gm.day == 1, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "no gm");
        if (gm == null) yield break;
        Check("exit_a_isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
        Check("exit_a_no_save_initial", !SaveManager.HasSaveData());
        int day = ExitDay();
        info.Add("exit_day=" + day);
        yield return WaitReal(0.6f);
        gm.day = day;
        gm.SkipCurrentDay();
        yield return WaitUntil(() => FlashbackR6Runtime.IsShowing && FlashbackR6Runtime.Player != null
            && FlashbackR6Runtime.Player.Plan != null && FlashbackR6Runtime.Player.Plan.day == day, 12f);
        bool showing = FlashbackR6Runtime.IsShowing && FlashbackR6Runtime.Player.Plan.day == day;
        Check("exit_a_show_started", showing, "day=" + gm.day + " state=" + gm.CurrentState);
        if (!showing) yield break;
        FlashbackR6Player p = FlashbackR6Runtime.Player;
        yield return WaitReal(1.6f);
        Check("exit_a_mid_show", p.Showing && p.Session.elapsed > 0.9f && gm.day == day && gm.CurrentState == GameState.Transitioning,
            "elapsed=" + p.Session.elapsed.ToString("0.00", Inv) + " day=" + gm.day + " state=" + gm.CurrentState);
        Check("exit_a_not_marked_seen", !SaveManager.HasSaveData() && !PlayerPrefs.HasKey("fb_seen_" + day) && !PlayerPrefs.HasKey("fbR6_seen_" + day));
        Check("exit_a_timescale_zero", Mathf.Approximately(Time.timeScale, 0f));
        WriteReport();
        yield return WaitReal(0.25f);
        Application.Quit(0);
    }

    private IEnumerator RunExitReloadB()
    {
        yield return EnsureSampleScene();
        GameManager gm = GameManager.Instance;
        Check("exit_b_scene", gm != null && gm.CurrentState == GameState.Normal, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "no gm");
        if (gm == null) yield break;
        Check("exit_b_day1_after_abort", gm.day == 1, "day=" + gm.day);
        Check("exit_b_no_save_from_abort", !SaveManager.HasSaveData(), SaveManager.GetSaveFilePath());
        int day = ExitDay();
        info.Add("exit_day=" + day);
        Check("exit_b_no_seen_flag", !PlayerPrefs.HasKey("fb_seen_" + day) && !PlayerPrefs.HasKey("fbR6_seen_" + day));
        yield return WaitReal(0.6f);
        gm.day = day;
        gm.SkipCurrentDay();
        yield return WaitUntil(() => FlashbackR6Runtime.IsShowing && FlashbackR6Runtime.Player != null
            && FlashbackR6Runtime.Player.Plan != null && FlashbackR6Runtime.Player.Plan.day == day, 12f);
        bool showing = FlashbackR6Runtime.IsShowing && FlashbackR6Runtime.Player.Plan.day == day;
        Check("exit_b_restart_show", showing, "day=" + gm.day + " state=" + gm.CurrentState);
        if (!showing) yield break;
        FlashbackR6Player p = FlashbackR6Runtime.Player;
        Check("exit_b_from_zero", p.Session.elapsed < 1.2f && p.Session.finishCount == 0 && p.Session.shotIndex == 0,
            "elapsed=" + p.Session.elapsed.ToString("0.00", Inv) + " shot=" + p.Session.shotIndex);
        yield return WaitReal(0.9f);
        p.DebugRequestSkip();
        yield return WaitShowEnd(3f);
        Check("exit_b_skip", p.LastFinishReason == FlashbackFinishReason.Skipped && p.Session.finishCount == 1, "reason=" + p.LastFinishReason);
        int nextDay = day + 1;
        yield return WaitUntil(() => gm.day == nextDay && gm.CurrentState == GameState.Normal, 10f);
        Check("exit_b_day_after", gm.day == nextDay && gm.CurrentState == GameState.Normal, "day=" + gm.day + " state=" + gm.CurrentState);
        yield return WaitReal(0.6f);
        string saveText = "";
        try { if (File.Exists(SaveManager.GetSaveFilePath())) saveText = File.ReadAllText(SaveManager.GetSaveFilePath()); } catch { }
        Check("exit_b_saved_day", saveText.Contains("\"day\": " + nextDay) || saveText.Contains("\"day\":" + nextDay), "day=" + nextDay + " len=" + saveText.Length);
    }

    private static int ExitDay()
    {
        int d = FlashbackR6Options.FromCommandLine().debugDay;
        return (d == 4 || d == 6 || d == 8) ? d : 6;
    }
}
