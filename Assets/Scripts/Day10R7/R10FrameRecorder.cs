using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Day10R7
{
    // R10 in-game frame capture: real rendered frames at a fixed wall-clock cadence (no window scraping).
    public class R10FrameRecorder : MonoBehaviour
    {
        static string dir;
        static bool booted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (booted) return;
            booted = true;
            string d = R7Day10Mode.ArgValue("-r10record");
            if (string.IsNullOrEmpty(d)) return;
            dir = Path.GetFullPath(d);
            var go = new GameObject("[R10Recorder]");
            DontDestroyOnLoad(go);
            go.AddComponent<R10FrameRecorder>();
        }

        int fps = 30;
        int jpegQ = 88;
        float maxSec = 420f;
        bool running;
        int frames;
        double firstAt, lastAt;
        float maxGap;
        int battleStartFrame = -1, openingEndFrame = -1, finishedFrame = -1, resultFrame = -1;
        string startScene = "";
        float startedReal, finishedReal = -1f;
        readonly List<object> markers = new List<object>();

        IEnumerator Start()
        {
            string fpsArg = R7Day10Mode.ArgValue("-r10fps");
            if (!string.IsNullOrEmpty(fpsArg)) int.TryParse(fpsArg, out fps);
            if (fps <= 0) fps = 30;
            string qArg = R7Day10Mode.ArgValue("-r10q");
            if (!string.IsNullOrEmpty(qArg)) int.TryParse(qArg, out jpegQ);
            if (jpegQ < 50) jpegQ = 88;
            string maxArg = R7Day10Mode.ArgValue("-r10max");
            if (!string.IsNullOrEmpty(maxArg) && float.TryParse(maxArg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float mx) && mx > 1f) maxSec = mx;
            Directory.CreateDirectory(dir);
            // wait for the day-10 flow (opening or direct battle)
            float w0 = Time.unscaledTime;
            while (R7BattleController.Instance == null && Time.unscaledTime - w0 < 600f) yield return null;
            var ctrl = R7BattleController.Instance;
            if (ctrl == null) { WriteMeta(false); yield break; }
            startScene = SceneManager.GetActiveScene().name;
            running = true;
            firstAt = Time.unscaledTimeAsDouble;
            double interval = 1.0 / fps;
            double nextAt = firstAt;
            double prevAt = firstAt;
            startedReal = Time.unscaledTime;
            int frameNo = 0;
            while (running)
            {
                yield return new WaitForEndOfFrame();
                double now = Time.unscaledTimeAsDouble;
                if (SceneManager.GetActiveScene().name != startScene) break;
                if (now + 1e-6 < nextAt) continue;
                double gap = now - prevAt;
                if (gap > maxGap) maxGap = (float)gap;
                prevAt = now;
                nextAt += interval;
                if (nextAt < now - interval * 2.0) nextAt = now + interval;
                if (ctrl == null) ctrl = R7BattleController.Instance;
                if (ctrl != null)
                {
                    if (battleStartFrame < 0 && ctrl.sim != null && ctrl.sim.battleStarted) battleStartFrame = frameNo;
                    if (openingEndFrame < 0 && ctrl.opening != null && !ctrl.opening.Active) openingEndFrame = frameNo;
                    if (finishedFrame < 0 && ctrl.finished) { finishedFrame = frameNo; finishedReal = Time.unscaledTime; }
                    if (resultFrame < 0 && ctrl.hud != null && (ctrl.hud.ResultVisible || R7Day10Flow.StoryEndingStarted || R7Day10Flow.NeutralShown)) resultFrame = frameNo;
                }
                Texture2D tex = null;
                try
                {
                    tex = ScreenCapture.CaptureScreenshotAsTexture();
                    if (tex != null)
                    {
                        byte[] jpg = tex.EncodeToJPG(jpegQ);
                        File.WriteAllBytes(Path.Combine(dir, "f_" + frameNo.ToString("D5") + ".jpg"), jpg);
                        frames++;
                        lastAt = now;
                    }
                }
                catch (Exception ex) { Debug.LogWarning("[R10Rec]" + ex.Message); }
                finally { if (tex != null) Destroy(tex); }
                frameNo++;
                if (finishedFrame >= 0 && finishedReal > 0f && Time.unscaledTime - finishedReal > 14f && !R7Day10Flow.StoryEndingStarted) break;
                if (Time.unscaledTime - startedReal > maxSec) break;
                if (frameNo % 150 == 0) WriteMeta(true);
            }
            running = false;
            WriteMeta(false);
            Debug.Log("[R10Rec] done frames=" + frames + " seconds=" + Math.Round(RecSeconds(), 2) + " fps=" + Math.Round(ActualFps(), 2));
            enabled = false;
        }

        double RecSeconds() { return lastAt > firstAt ? lastAt - firstAt : 0.0; }
        double ActualFps() { double s = RecSeconds(); return s > 0.05 ? (frames - 1) / s : 0.0; }

        void WriteMeta(bool partial)
        {
            try
            {
                var m = new Dictionary<string, object>
                {
                    ["frames"] = frames, ["seconds"] = Math.Round(RecSeconds(), 3), ["actual_fps"] = Math.Round(ActualFps(), 3),
                    ["target_fps"] = fps, ["max_gap_s"] = Math.Round(maxGap, 3),
                    ["width"] = Screen.width, ["height"] = Screen.height,
                    ["battleStartFrame"] = battleStartFrame, ["openingEndFrame"] = openingEndFrame,
                    ["finishedFrame"] = finishedFrame, ["resultFrame"] = resultFrame, ["partial"] = partial,
                };
                File.WriteAllText(Path.Combine(dir, "r10_record.json"), Day10.Json.Write(m, true), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
