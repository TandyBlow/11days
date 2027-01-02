using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    // Dev/acceptance scenario driver: -r5scenario <name> -r5out <dir> [-r5w W -r5h H].
    public partial class R5ScenarioRunner : MonoBehaviour
    {
        private static bool attached;
        private string scenario;
        private string outDir;
        private readonly List<string> checks = new List<string>();
        private int pass, fail;
        private float startTime;
        private Camera cam;
        private Camera uiCam;
        private RenderTexture rt;
        private Canvas mainCanvas;
        private int savedMask;
        private int savedLayer;
        private bool maskSaved;
        private R5MobileUI ui;
        private int cachedCafeUid = -1;
        private readonly List<RectInt> roadRects = new List<RectInt>();
        private int rtW = 2340, rtH = 1080;
        private string frameDir;
        private float frameInterval = 0.125f;
        private float frameNextAt;
        private int frameIdx;
        private RenderTexture frameRt;
        private Texture2D frameTex;
        private string frameLogPath;
        private StreamWriter frameLog;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            string[] args = Environment.GetCommandLineArgs();
            string scen = ArgOf(args, "-r5scenario");
            if (string.IsNullOrEmpty(scen)) return;
            if (attached) return;
            attached = true;
            var go = new GameObject("[R5ScenarioRunner]");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<R5ScenarioRunner>();
            r.scenario = scen;
            r.outDir = ArgOf(args, "-r5out") ?? Path.Combine(Application.persistentDataPath, "r5out");
            string w = ArgOf(args, "-r5w");
            string h = ArgOf(args, "-r5h");
            int v;
            if (w != null && int.TryParse(w, out v)) r.rtW = v;
            if (h != null && int.TryParse(h, out v)) r.rtH = v;
            r.frameDir = ArgOf(args, "-r5frames");
            r.frameLogPath = ArgOf(args, "-r5framelog");
            string fr = ArgOf(args, "-r5fps");
            if (fr != null && float.TryParse(fr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float fv) && fv > 0f) r.frameInterval = 1f / fv;
        }

        private static string ArgOf(string[] args, string key)
        {
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == key) return args[i + 1];
            return null;
        }

        private void Start()
        {
            Application.runInBackground = true;
            Directory.CreateDirectory(outDir);
            startTime = Time.realtimeSinceStartup;
            StartCoroutine(RunAll());
        }

        private IEnumerator RunAll()
        {
            int code = 0;
            bool keepEntryScene = scenario == "r5_full9" || scenario == "r7_full9" || scenario == "r7_town" || scenario == "r7_r72" || scenario == "r7_r73" || scenario == "r5_entry" || scenario == "r5_tail" || scenario == "r6_tutorial" || scenario == "r1222b1_probe"
                || scenario == "r6_skin_load" || scenario == "r6_skin_restart" || scenario == "r6_load_check" || scenario == "r6_badsave"
                || scenario == "r61_formal_reload" || scenario == "r114_town" || scenario == "r114_reload"
                || scenario == "r1162_build8" || scenario == "r1162_cycles" || scenario == "r1171_perf" || scenario == "r121_perf"
                || scenario == "r1211_plan" || scenario == "r1211_reload" || scenario == "r1211_perf"
                || scenario == "r1211_make_save" || scenario == "r1211_verify_seed"
                || scenario == "r1237b_load" || scenario == "r1237b_tutorial_pause" || scenario == "r7_r1237b_day9" || scenario == "r7_r1237b_day10_reload"
                || scenario == "r7_r1237b_v4_migrate" || scenario == "r1237b_water" || scenario == "r1237b_chain" || scenario == "r1237b_transition"
                || scenario == "r123_tutorial_manual"
                || scenario == "r123_manual_e2e" || scenario == "r123_menu_showcase" || scenario == "r123_full9_manual" || scenario == "r1236_menu" || scenario == "r1236_click" || scenario == "r1236_icons" || scenario == "r1236_blink" || scenario == "r1236_play" || scenario == "r1237_save2" || scenario == "r1237_residence"
                || scenario == "r124_gate" || scenario == "r124_ui" || scenario == "r124_media"
                || scenario == "r1241_transition" || scenario == "r1241_skip"
                || scenario == "r1241_speed" || scenario == "r1241_settings" || scenario == "r1241_demolish"
                || scenario == "r1241_placement" || scenario == "r1241_construction" || scenario == "r1242_intro"
                || scenario == "r1242_drop"
                || scenario == "r1243_transition" || scenario == "r1243_tutorial";
            if (!keepEntryScene && SceneManager.GetActiveScene().name != "SampleScene")
            {
                SceneManager.LoadScene("SampleScene");
                yield return null;
                yield return null;
            }
            yield return null;
            IEnumerator body = null;
            switch (scenario)
            {
                case "r5_smoke": body = RunSmoke(); break;
                case "r5_ref": body = RunRef(); break;
                case "r5_res": body = RunRes(); break;
                case "r5_touch": body = RunTouch(); break;
                case "r5_full9": body = RunFull9(); break;
                case "r7_full9": body = RunFull9(); break;
                case "r7_town": body = RunR7Town(); break;
                case "r7_battle": body = RunR7Battle(); break;
                case "r7_r8": body = RunR8(); break;
                case "r7_r9": body = RunR9(); break;
                case "r7_r72": body = RunR72(); break;
                case "r7_r73": body = RunR73(); break;
                case "r7_r73_gallery": body = RunR73Gallery(); break;
                case "r5_entry": body = RunEntryOnly(); break;
                case "r5_tail": body = RunTailOnly(); break;
                case "r6_tutorial": body = RunR6Tutorial(ArgOf(Environment.GetCommandLineArgs(), "-r6tutmode") ?? "cold"); break;
                case "r6_catalog": body = RunR6Catalog(); break;
                case "r6_skin_save": body = RunR6SkinSave(); break;
                case "r6_skin_load": body = RunR6SkinLoad(); break;
                case "r6_skin_restart": body = RunR6SkinRestart(); break;
                case "r6_load_check": body = RunR6LoadCheck(); break;
                case "r6_badsave": body = RunR6BadSave(); break;
                case "r6_ending": body = RunR6Ending(); break;
                case "r6_freebuild_probe": body = RunR6FreeBuildProbe(); break;
                case "r6_freebuild_check": body = RunR6FreeBuildCheck(); break;
                case "r6_skin_sweep": body = RunR6SkinSweep(); break;
                case "r6_perf": body = RunR6Perf(); break;
                case "r6_daycycle": body = RunR6DayCycle(); break;
                case "r61_check": body = RunR61Check(); break;
                case "r61_place": body = RunR61Place(); break;
                case "r61_formal": body = RunR61Formal(); break;
                case "r61_formal_reload": body = RunR61FormalReload(); break;
                case "r7_day9_export": body = RunR7Day9Export(); break;
                case "r61_visual": body = RunR61Visual(); break;
                case "r61_perf": body = RunR61Perf(); break;
                case "r114_catalog": body = RunR114Catalog(); break;
                case "r114_town": body = RunR114Town(); break;
                case "r114_layouts": body = RunR114Layouts(); break;
                case "r114_flow": body = RunR114Flow(); break;
                case "r114_reload": body = RunR114Reload(); break;
                case "r116_build": body = RunR116Build(); break;
                case "r116_perf": body = RunR116Perf(); break;
                case "r1162_build8": body = RunR1162Build8(); break;
                case "r1162_cycles": body = RunR1162Cycles(); break;
                case "r1162_battlefile": body = RunR1162BattleFile(); break;
                case "r1171_perf": body = RunR1171Perf(); break;
                case "r121_perf": body = RunR121Perf(); break;
                case "r1211_plan": body = RunR1211Plan(); break;
                case "r1211_reload": body = RunR1211Reload(); break;
                case "r1211_perf": body = RunR1211Perf(); break;
                case "r1211_make_save": body = RunR1211MakeSave(); break;
                case "r1211_verify_seed": body = RunR1211VerifySeed(); break;
                case "r1212_g": body = RunR1212G(); break;
                case "r1212_perf": body = RunR1212Perf(); break;
                case "r1213_day10": body = RunR1213Day10(); break;
                case "r1213_houses": body = RunR1213HousesScenario(); break;
                case "r1213_shots": body = RunR1213Shots(); break;
                case "r1213_dense": body = RunR1213Dense(); break;
                case "r1214_perf": body = RunR1214Perf(); break;
                case "r1214_c": body = RunR1214C(); break;
                case "r1214_shots": body = RunR1214Shots(); break;
                case "r1222b1_probe": body = RunR1222B1Probe(); break;
                case "r123_place": body = RunR123Place(); break;
                case "r123_road": body = RunR123Road(); break;
                case "r123_tutorial_manual": body = RunR123TutorialManual(); break;
                case "r123_manual_e2e": body = RunR123ManualE2E(); break;
                case "r123_const_art": body = RunR123ConstArt(); break;
                case "r123_seams": body = RunR123Seams(); break;
                case "r123_menu_showcase": body = RunR123MenuShowcase(); break;
                case "r123_full9_manual": body = RunR123Full9Manual(); break;
                case "r1236_menu": body = RunR1236Menu(); break;
                case "r1236_hud": body = RunR1236Hud(); break;
                case "r1236_click": body = RunR1236Click(EconomyR3Mode.Enabled); break;
                case "r1236_icons": body = RunR1236Icons(); break;
                case "r1236_blink": body = RunR1236Blink(); break;
                case "r1236_play": body = RunR1236Play(); break;
                case "r1237_time": body = RunR1237Time(); break;
                case "r1237_residence": body = RunR1237Residence(); break;
                case "r1237_settings": body = RunR1237Settings(); break;
                case "r1237_kira": body = RunR1237Kira(); break;
                case "r1237_ocean": body = RunR1237Ocean(); break;
                case "r1237_save1": body = RunR1237Save1(); break;
                case "r1237_save2": body = RunR1237Save2(); break;
                case "r1237_tape_ui": body = RunR1237TapeUi(); break;
                case "r1237_tape_sea": body = RunR1237TapeSea(); break;
                case "r1237b_save_fault": body = RunR1237bSaveFault(); break;
                case "r1237b_load": body = RunR1237bLoad(); break;
                case "r7_r1237b_day9": body = RunR7R1237bDay9(); break;
                case "r7_r1237b_day10_reload": body = RunR7R1237bDay10Reload(); break;
                case "r7_r1237b_v4_migrate": body = RunR7R1237bV4Migrate(); break;
                case "r1237b_tutorial_pause": body = RunR1237bTutorialPause(); break;
                case "r1237b_icons": body = RunR1237bIcons(); break;
                case "r1237b_water": body = RunR1237bWater(); break;
                case "r1237b_sea": body = RunR1237bSea(); break;
                case "r1237b_settings_set": body = RunR1237bSettingsSet(); break;
                case "r1237b_settings_check": body = RunR1237bSettingsCheck(); break;
                case "r1237b_chain": body = RunR1237bChain(); break;
                case "r1237b_transition": body = RunR1237bTransition(); break;
                case "r124_gate": body = RunR124Gate(); break;
                case "r124_save": body = RunR124Save(); break;
                case "r124_ui": body = RunR124Ui(); break;
                case "r124_media": body = RunR124Media(); break;
                case "r1241_transition": body = RunR1241Transition(); break;
                case "r1241_skip": body = RunR1241Skip(); break;
                case "r1241_shadows": body = RunR1241Shadows(); break;
                case "r1241_plaza": body = RunR1241Plaza(); break;
                case "r1241_labels": body = RunR1241Labels(); break;
                case "r1241_speed": body = RunR1241Speed(); break;
                case "r1241_settings": body = RunR1241Settings(); break;
                case "r1241_demolish": body = RunR1241Demolish(); break;
                case "r1241_placement": body = RunR1241Placement(); break;
                case "r1241_construction": body = RunR1241Construction(); break;
                case "r1242_drop": body = RunR1242Drop(); break;
                case "r1242_intro": body = RunR1242Intro(); break;
                case "r1243_transition": body = RunR1243Transition(); break;
                case "r1243_preview": body = RunR1243Preview(); break;
                case "r1243_geometry": body = RunR1243Geometry(); break;
                case "r1243_speed": body = RunR1243Speed(); break;
                case "r1243_wheel": body = RunR1243Wheel(); break;
                case "r1243_tutorial": body = RunR1243Tutorial(); break;
                case "r1243_art": body = RunR1243Art(); break;
                case "r1243_construction": body = RunR1243Construction(); break;
                case "r1243_missing": body = RunR1243Missing(); break;
                default: Check("unknown scenario " + scenario, false); break;
            }
            if (body != null)
            {
                while (true)
                {
                    bool moved = false;
                    object cur = null;
                    Exception caught = null;
                    try
                    {
                        moved = body.MoveNext();
                        if (moved) cur = body.Current;
                    }
                    catch (Exception e)
                    {
                        caught = e;
                    }
                    if (caught != null)
                    {
                        fail++;
                        checks.Add("FAIL exception: " + caught);
                        Debug.LogError("[R5Scenario] " + caught);
                        break;
                    }
                    if (!moved) break;
                    yield return cur;
                }
            }
            frameDir = null;
            if (frameLog != null) { try { frameLog.Flush(); frameLog.Dispose(); } catch { } frameLog = null; }
            frameLogPath = null;
            if (fail > 0) code = 1;
            WriteResult();
            yield return null;
            Application.Quit(code);
        }

        private static string CsvField(string s)
        {
            if (s == null) return "";
            if (s.IndexOf(',') < 0 && s.IndexOf('"') < 0 && s.IndexOf('\n') < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        private void LogFrame()
        {
            if (frameLog == null)
            {
                string dir = Path.GetDirectoryName(frameLogPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                frameLog = new StreamWriter(frameLogPath, false, new UTF8Encoding(false)) { AutoFlush = true };
                frameLog.WriteLine("frame,time,dt,scene,state,day,handoff,step,obj,reveal,title,dialogue,board,kiraPose,oldKira,oldHud,inGameUiOn,r5,r5Built,r5Owning,r5Active,r5Hud,hudAlpha,catalog,placement,kiraVisible,tutObj,legacyN,legacyNames");
            }
            GameManager gm = GameManager.Instance;
            object h = F9Handoff();
            bool hStarted = F9HStarted(h);
            bool hEnabled = F9BoolProp(h, "enabled");
            object stepObj = F9Prop(h, "TutorialStep");
            object revealObj = F9Prop(h, "RevealProgress");
            object titleObj = F9Prop(h, "TitleAlpha");
            R5MobileUI r = R5MobileUI.Instance;
            UIManager mgr = UIManager.Instance;
            string names = "";
            int legacyN = CountLegacyVisible(out names);
            string handoffState = h != null && hEnabled ? (hStarted ? "Tutorial" : "Tail") : (h != null ? "Done" : "none");
            frameLog.WriteLine(string.Join(",", new[]
            {
                Time.frameCount.ToString(), Time.unscaledTime.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
                Time.unscaledDeltaTime.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
                CsvField(SceneManager.GetActiveScene().name),
                gm != null ? gm.CurrentState.ToString() : "-", gm != null ? gm.day.ToString() : "-",
                handoffState, stepObj != null ? stepObj.ToString() : "-", CsvField(F9Prop(h, "ObjectiveText") as string ?? ""),
                revealObj is float rv ? rv.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "0",
                titleObj is float ta ? ta.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "0",
                F9BoolProp(h, "DialogueVisible") ? "1" : "0", F9BoolProp(h, "BoardVisible") ? "1" : "0",
                F9Prop(h, "KiraPose") as string ?? "-", F9BoolProp(h, "OldKiraShown") ? "1" : "0", F9BoolProp(h, "HudShown") ? "1" : "0",
                mgr != null && mgr.InGameUIParent != null && mgr.InGameUIParent.gameObject.activeInHierarchy ? "1" : "0",
                r != null ? "1" : "0", r != null && r.Built ? "1" : "0", r != null && r.Owning ? "1" : "0",
                r != null && r.Active ? "1" : "0", r != null && r.HudVisible ? "1" : "0",
                r != null ? r.HudAlpha.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "0",
                r != null && r.catalog != null && r.catalog.IsOpen ? "1" : "0",
                r != null && r.placement != null ? r.placement.CurrentMode.ToString() : "-",
                r != null && r.kira != null && r.kira.Visible ? "1" : "0",
                r != null && r.TutorialObjectiveVisible ? "1" : "0",
                legacyN.ToString(), CsvField(names),
            }));
        }

        private void Update()
        {
            if (!string.IsNullOrEmpty(frameLogPath)) LogFrame();
            if (string.IsNullOrEmpty(frameDir)) return;
            if (frameNextAt <= 0f) { Directory.CreateDirectory(frameDir); frameNextAt = Time.unscaledTime + 0.15f; return; }
            if (Time.unscaledTime < frameNextAt) return;
            frameNextAt = Time.unscaledTime + frameInterval;
            if (rt != null)
            {
                const int fw = 1170, fh = 540;
                if (frameRt == null)
                {
                    frameRt = new RenderTexture(fw, fh, 0, RenderTextureFormat.ARGB32);
                    frameRt.Create();
                    frameTex = new Texture2D(fw, fh, TextureFormat.RGB24, false);
                }
                Graphics.Blit(rt, frameRt);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = frameRt;
                frameTex.ReadPixels(new Rect(0, 0, fw, fh), 0, 0, false);
                frameTex.Apply(false, false);
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(frameDir, "f_" + frameIdx.ToString("00000") + ".jpg"), frameTex.EncodeToJPG(88));
            }
            else
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(frameDir, "f_" + frameIdx.ToString("00000") + ".png"));
            }
            frameIdx++;
        }

        private void Check(string name, bool ok)
        {
            if (ok) pass++;
            else fail++;
            checks.Add((ok ? "PASS " : "FAIL ") + name);
            Debug.Log("[R5Scenario] " + (ok ? "PASS " : "FAIL ") + name);
        }

        private void WriteResult()
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"scenario\": \"").Append(scenario).Append("\",\n");
            sb.Append("  \"pass\": ").Append(pass).Append(",\n");
            sb.Append("  \"fail\": ").Append(fail).Append(",\n");
            sb.Append("  \"elapsed_seconds\": ").Append((Time.realtimeSinceStartup - startTime).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"checks\": [\n");
            for (int i = 0; i < checks.Count; i++)
            {
                sb.Append("    \"").Append(checks[i].Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\"");
                if (i + 1 < checks.Count) sb.Append(",");
                sb.Append("\n");
            }
            sb.Append("  ]\n}\n");
            string path = Path.Combine(outDir, "result_" + scenario + ".json");
            try { File.WriteAllText(path, sb.ToString(), Encoding.UTF8); } catch { }
        }

        // ===== waits

        private IEnumerator WaitActive(float timeout = 30f)
        {
            float t = 0f;
            while (t < timeout)
            {
                ui = R5MobileUI.Instance;
                if (ui != null && ui.Active && ui.HudVisible && ui.Meta.u > 0.01f) break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return null;
            yield return null;
        }

        private IEnumerator WaitReal(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        }

        private IEnumerator WaitFrames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        // ===== RT capture

        private IEnumerator BeginRt(int w, int h)
        {
            if (cam == null) cam = Camera.main;
            if (rt != null)
            {
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                rt = null;
            }
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            rt.Create();
            if (uiCam == null)
            {
                var go = new GameObject("R5UiCam");
                uiCam = go.AddComponent<Camera>();
                uiCam.orthographic = true;
                uiCam.orthographicSize = 5f;
                uiCam.nearClipPlane = 0.1f;
                uiCam.farClipPlane = 100f;
                uiCam.clearFlags = CameraClearFlags.Depth;
                uiCam.cullingMask = 1 << 5;
                uiCam.allowHDR = false;
                uiCam.allowMSAA = false;
                uiCam.transform.position = new Vector3(0f, 0f, -10f);
            }
            uiCam.enabled = true;
            uiCam.targetTexture = rt;
            uiCam.depth = cam.depth + 5;
            cam.targetTexture = rt;
            UIManager mgr = UIManager.Instance;
            mainCanvas = mgr.MainCanvas;
            mainCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            mainCanvas.worldCamera = uiCam;
            mainCanvas.planeDistance = 1f;
            if (!maskSaved)
            {
                savedMask = cam.cullingMask;
                savedLayer = mainCanvas.gameObject.layer;
                maskSaved = true;
            }
            mainCanvas.gameObject.layer = 5;
            cam.cullingMask = savedMask & ~(1 << 5);
            Canvas.ForceUpdateCanvases();
            yield return null;
            yield return null;
            if (R5MobileUI.Instance != null)
            {
                R5MobileUI.Instance.ForceRelayout();
                yield return null;
                yield return null;
            }
            Canvas.ForceUpdateCanvases();
        }

        private IEnumerator EndRt()
        {
            if (uiCam != null)
            {
                uiCam.targetTexture = null;
                uiCam.enabled = false;
            }
            if (rt != null && cam != null)
            {
                cam.targetTexture = null;
                cam.enabled = true;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                rt = null;
            }
            if (mainCanvas != null)
            {
                mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                mainCanvas.worldCamera = null;
                if (maskSaved) mainCanvas.gameObject.layer = savedLayer;
            }
            if (maskSaved && cam != null) { cam.cullingMask = savedMask; maskSaved = false; }
            Canvas.ForceUpdateCanvases();
            yield return null;
            yield return null;
            mainCanvas = null;
            if (R5MobileUI.Instance != null)
            {
                R5MobileUI.Instance.ForceRelayout();
                yield return null;
            }
        }

        private IEnumerator Grab(string fileName, bool uiOnly = false)
        {
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            CameraClearFlags oldUiFlags = uiCam != null ? uiCam.clearFlags : CameraClearFlags.Depth;
            Color oldUiBg = uiCam != null ? uiCam.backgroundColor : Color.black;
            if (uiOnly)
            {
                if (cam != null) cam.enabled = false;
                if (uiCam != null)
                {
                    uiCam.clearFlags = CameraClearFlags.SolidColor;
                    uiCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                }
                yield return new WaitForEndOfFrame();
            }
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            RenderTexture.active = prev;
            if (uiOnly)
            {
                if (cam != null) cam.enabled = true;
                if (uiCam != null) { uiCam.clearFlags = oldUiFlags; uiCam.backgroundColor = oldUiBg; }
            }
            yield return null;
        }

        private void LogHierarchy(string label, RectTransform rt, int depth)
        {
            if (rt == null) { Debug.Log("[R5Dbg] " + label + " = null"); return; }
            CanvasRenderer cr = rt.GetComponent<CanvasRenderer>();
            Image img = rt.GetComponent<Image>();
            CanvasGroup cg = rt.GetComponent<CanvasGroup>();
            Debug.Log("[R5Dbg] " + label + " go=" + rt.name + " actSelf=" + rt.gameObject.activeSelf + " actInH=" + rt.gameObject.activeInHierarchy
                + " scale=" + rt.localScale + " lossyScale=" + rt.lossyScale + " wpos=" + rt.position + " rect=" + rt.rect
                + " crA=" + (cr != null ? cr.GetAlpha() : -1f) + " crCull=" + (cr != null && cr.cull)
                + " img=" + (img != null ? (img.sprite != null ? img.sprite.name : "null") + ":" + img.color : "none")
                + " cg=" + (cg != null ? cg.alpha : -1f) + " layer=" + rt.gameObject.layer);
            if (depth <= 0) return;
            for (int i = 0; i < rt.childCount && i < 8; i++) LogHierarchy(label + "/" + i, rt.GetChild(i) as RectTransform, depth - 1);
        }

        private string Sc(Vector3 world)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            return "(" + s.x.ToString("0") + "," + s.y.ToString("0") + ")";
        }

        private void LogPlacementDiag(int px, int py, BuildingData data)
        {
            GridSystem grid = ui.Grid;
            Vector3 p0 = grid.GetWorldPosition(px, py);
            Vector3 ex = grid.GetWorldPosition(px + 1, py) - p0;
            Vector3 ey = grid.GetWorldPosition(px, py + 1) - p0;
            Vector3 p1 = p0 + ex * data.width;
            Vector3 p3 = p0 + ey * data.height;
            Vector3 p2 = p1 + ey * data.height;
            Debug.Log("[R5Dbg] grid cell=" + px + "," + py + " ex=" + ex.ToString("0.000") + " ey=" + ey.ToString("0.000") + " w=" + data.width + " h=" + data.height);
            Debug.Log("[R5Dbg] corners px p0=" + Sc(p0) + " p1=" + Sc(p1) + " p2=" + Sc(p2) + " p3=" + Sc(p3) + " ortho=" + cam.orthographicSize.ToString("0.00") + " screen=" + Screen.width + "x" + Screen.height);
            FieldInfo fi = typeof(BuildManager).GetField("previewObject", BindingFlags.Instance | BindingFlags.NonPublic);
            GameObject po = fi != null ? fi.GetValue(ui.bm) as GameObject : null;
            if (po != null)
            {
                Renderer[] rs = po.GetComponentsInChildren<Renderer>();
                string rb = "";
                if (rs.Length > 0) rb = " boundsMin=" + Sc(rs[0].bounds.min) + " boundsMax=" + Sc(rs[0].bounds.max) + " center=" + Sc(rs[0].bounds.center);
                Debug.Log("[R5Dbg] previewObj pos=" + po.transform.position.ToString("0.00") + " px=" + Sc(po.transform.position) + rb);
            }
            else Debug.Log("[R5Dbg] previewObj null");
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt != null && rt.engine != null)
            {
                foreach (ER3Building b in rt.engine.buildings)
                {
                    if (b.uid != 8) continue;
                    BuildingInstance bi = rt.InstanceForUid(8);
                    if (bi != null) Debug.Log("[R5Dbg] uid8 bid=" + b.bid + " x=" + b.x + " y=" + b.y + " w=" + b.w + " h=" + b.h + " instPos=" + bi.transform.position.ToString("0.00") + " px=" + Sc(bi.transform.position) + " gridP=" + Sc(grid.GetWorldPosition(b.x, b.y)));
                    break;
                }
            }
        }

        private string LayoutJson(string stateName)
        {
            R5Metrics m = ui.Meta;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("{\n  \"state\": \"").Append(stateName).Append("\",\n");
            sb.Append("  \"fullW\": ").Append(m.FullW.ToString("0.##", inv)).Append(", \"fullH\": ").Append(m.FullH.ToString("0.##", inv)).Append(",\n");
            sb.Append("  \"safeW\": ").Append(m.W.ToString("0.##", inv)).Append(", \"safeH\": ").Append(m.H.ToString("0.##", inv)).Append(", \"u\": ").Append(m.u.ToString("0.#####", inv)).Append(",\n");
            Rect sn = m.safeNorm;
            sb.Append("  \"safeNorm\": [").Append(sn.xMin.ToString("0.####", inv)).Append(", ").Append(sn.yMin.ToString("0.####", inv)).Append(", ").Append(sn.xMax.ToString("0.####", inv)).Append(", ").Append(sn.yMax.ToString("0.####", inv)).Append("],\n");
            sb.Append("  \"bounds\": [\n");
            List<KeyValuePair<string, Rect>> list = ui.CollectLayoutBounds();
            for (int i = 0; i < list.Count; i++)
            {
                Rect r = list[i].Value;
                sb.Append("    {\"name\": \"").Append(list[i].Key).Append("\", \"x\": ").Append(r.x.ToString("0.##", inv))
                    .Append(", \"y\": ").Append(r.y.ToString("0.##", inv)).Append(", \"w\": ").Append(r.width.ToString("0.##", inv))
                    .Append(", \"h\": ").Append(r.height.ToString("0.##", inv)).Append("}");
                if (i + 1 < list.Count) sb.Append(",");
                sb.Append("\n");
            }
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }

        private void SaveLayout(string stateName)
        {
            try { File.WriteAllText(Path.Combine(outDir, "layout_" + stateName + ".json"), LayoutJson(stateName), Encoding.UTF8); } catch { }
        }

        // ===== staging helpers

        private void InvokePrivate(object target, string method)
        {
            MethodInfo mi = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi != null) mi.Invoke(target, null);
        }

        private IEnumerator PrepareDay(int day)
        {
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            float t = 0f;
            while ((r3 == null || r3.engine == null) && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
            if (gm == null || r3 == null || r3.engine == null) yield break;
            gm.day = day;
            InvokePrivate(gm, "StartNewDay");
            yield return null;
            yield return null;
            if (R5MobileUI.Instance != null) R5MobileUI.Instance.DevSkipDayIntro();
            yield return null;
        }

        private int TrySpawn(string bid, int x, int y, bool isTrue = false)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildManager bm = BuildManager.Instance;
            if (r3 == null || r3.engine == null || bm == null) return -1;
            BuildingData data = r3.DataFor(bid, isTrue);
            if (data == null) return -1;
            int uid = r3.EnginePlace(data, x, y);
            if (uid < 0) return -1;
            GridSystem grid = bm.GetGrid();
            Vector3 pos = grid.GetWorldPosition(x, y);
            GameObject go = Instantiate(data.prefab, pos, Quaternion.identity, bm.buildingParent);
            BuildingInstance inst = go.GetComponent<BuildingInstance>();
            if (inst == null) { Destroy(go); return -1; }
            r3.BindPlaced(inst, data, uid);
            grid.PlaceObjectOnArea(x, y, data.width, data.height, new PlacedObject(data, x, y, inst));
            if (data.buildingType == BuildingType.Road) inst.RefreshRoadSprite();
            if (bid == "road") roadRects.Add(new RectInt(x, y, data.width, data.height));
            return uid;
        }

        private bool CanPlace(string bid, int x, int y)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingData data = r3.DataFor(bid, false);
            return data != null && r3.CanPlaceBuilding(data, x, y);
        }

        private static bool Touches(RectInt a, RectInt b)
        {
            bool xAdj = (a.xMax == b.xMin || b.xMax == a.xMin) && (Mathf.Min(a.yMax, b.yMax) > Mathf.Max(a.yMin, b.yMin));
            bool yAdj = (a.yMax == b.yMin || b.yMax == a.yMin) && (Mathf.Min(a.xMax, b.xMax) > Mathf.Max(a.xMin, b.xMin));
            return xAdj || yAdj;
        }

        private bool FindRoadCell(ER3Building f, out int bx, out int by)
        {
            bx = by = 0;
            int fx = f.x, fy = f.y, fw = f.w, fh = f.h;
            var cands = new List<Vector2Int>();
            for (int y = fy - 4; y <= fy + fh + 2; y++)
                for (int x = fx - 4; x <= fx + fw + 2; x++)
                    cands.Add(new Vector2Int(x, y));
            cands.Sort((a, b) =>
            {
                int da = Mathf.Abs(a.x - fx) + Mathf.Abs(a.y - fy);
                int db = Mathf.Abs(b.x - fx) + Mathf.Abs(b.y - fy);
                return da.CompareTo(db);
            });
            foreach (Vector2Int c in cands)
            {
                if (!CanPlace("road", c.x, c.y)) continue;
                var rr = new RectInt(c.x, c.y, 2, 2);
                var fr = new RectInt(fx, fy, fw, fh);
                if (Touches(rr, fr)) { bx = c.x; by = c.y; return true; }
            }
            return false;
        }

        private void ExtendRoads(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (roadRects.Count == 0) break;
                RectInt last = roadRects[roadRects.Count - 1];
                bool placed = false;
                int[] dirs = { 1, 0, 0, 1, -1, 0, 0, -1 };
                // prefer horizontal lines first
                int[] order = { 0, 1, 6, 7, 2, 3, 4, 5 };
                foreach (int oi in order)
                {
                    int dx = dirs[(oi % 4) * 2];
                    int dy = dirs[(oi % 4) * 2 + 1];
                    int nx = dx > 0 ? last.xMax : (dx < 0 ? last.x - 2 : last.x);
                    int ny = dy > 0 ? last.yMax : (dy < 0 ? last.y - 2 : last.y);
                    if (CanPlace("road", nx, ny))
                    {
                        if (TrySpawn("road", nx, ny) >= 0) { placed = true; break; }
                    }
                }
                if (!placed) break;
            }
        }

        private int PlaceAdjacent(string bid)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingData data = r3.DataFor(bid, false);
            if (data == null || data.prefab == null) return -1;
            for (int ri = 0; ri < roadRects.Count; ri++)
            {
                RectInt rr = roadRects[ri];
                var cands = new List<Vector2Int>();
                for (int y = rr.y - data.height - 1; y <= rr.yMax + 1; y++)
                    for (int x = rr.x - data.width - 1; x <= rr.xMax + 1; x++)
                    {
                        var a = new RectInt(x, y, data.width, data.height);
                        if (Touches(a, rr)) cands.Add(new Vector2Int(x, y));
                    }
                cands.Sort((a, b) =>
                {
                    int da = Mathf.Abs(a.x - rr.x) + Mathf.Abs(a.y - rr.y);
                    int db = Mathf.Abs(b.x - rr.x) + Mathf.Abs(b.y - rr.y);
                    return da.CompareTo(db);
                });
                foreach (Vector2Int c in cands)
                {
                    if (!r3.CanPlaceBuilding(data, c.x, c.y)) continue;
                    int uid = TrySpawn(bid, c.x, c.y);
                    if (uid >= 0) return uid;
                }
            }
            return -1;
        }

        private IEnumerator StageTown()
        {
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) yield break;
            int stageDay = 6;
            if (r3.config != null)
            {
                string[] need = { "courtyard_house", "cafe", "grocery", "flower_shop", "farm", "apartment", "clinic", "stall", "coastal_restaurant" };
                foreach (string id in need)
                {
                    ER3BuildingDef def = r3.engine.Def(id);
                    if (def != null && def.day > stageDay) stageDay = def.day;
                }
            }
            if (stageDay > 8) stageDay = 8;
            yield return PrepareDay(stageDay);
            r3 = EconomyR3Runtime.Instance;
            var e = r3.engine;
            e.funds = 5200;
            e.stock = 180;
            r3.SyncHud();
            roadRects.Clear();
            ER3Building f = e.fountain;
            int rx, ry;
            if (f != null && FindRoadCell(f, out rx, out ry))
            {
                TrySpawn("road", rx, ry);
                ExtendRoads(5);
            }
            string[] order = { "cafe", "courtyard_house", "harbor_hut", "garden_cabin", "grocery", "flower_shop", "bakery", "farm", "apartment", "stall", "clinic", "coastal_restaurant", "bench", "big_tree", "flowerbed", "lamp" };
            foreach (string bid in order)
            {
                int uid = PlaceAdjacent(bid);
                if (bid == "cafe" && uid >= 0) cachedCafeUid = uid;
            }
            // complete construction quickly with a handful of engine ticks
            for (int i = 0; i < 8; i++) e.Tick();
            e.EnsureComputed();
            r3.SyncHud();
            r3.SyncAllVisuals();
            r3.RefreshRoadSprites();
            Debug.Log("[R5Scenario] staged day=" + e.day + " buildings=" + e.buildings.Count + " roads=" + roadRects.Count + " cafe=" + cachedCafeUid + " funds=" + e.funds);
            yield return null;
            yield return null;
            if (R5MobileUI.Instance != null) R5MobileUI.Instance.DevSkipDayIntro();
            yield return null;
        }

        private int CountLegacyVisible(out string names)
        {
            names = "";
            UIManager mgr = UIManager.Instance;
            if (mgr == null || ui == null) return -1;
            Transform mama = mgr.InGameUIParent;
            int visible = 0;
            for (int i = 0; i < mama.childCount; i++)
            {
                Transform c = mama.GetChild(i);
                if (c == ui.root || c.name == "DayGrade") continue;
                if (!c.gameObject.activeSelf) continue;
                CanvasGroup cg = c.GetComponent<CanvasGroup>();
                if (cg != null && cg.alpha <= 0.01f) continue;
                visible++;
                names += c.name + ",";
            }
            return visible;
        }

        private void CheckLegacyHidden()
        {
            UIManager mgr = UIManager.Instance;
            if (mgr == null || ui == null) { Check("legacy hidden: no manager", false); return; }
            string names;
            int visible = CountLegacyVisible(out names);
            Check("legacy roots hidden (" + names + ")", visible == 0);
        }

        // ===== scenarios

        private IEnumerator RunSmoke()
        {
            yield return WaitActive();
            Check("R5 active", ui != null && ui.Active);
            Check("R5 hud visible", ui != null && ui.HudVisible);
            Check("R5 meta valid", ui != null && ui.Meta.W > 100f && ui.Meta.H > 100f && ui.Meta.u > 0.1f);
            Sprite spDate = R5Sprites.Get("date");
            Debug.Log("[R5Smoke] date=" + (spDate == null ? "null" : spDate.name + " tex=" + (spDate.texture == null ? "null" : spDate.texture.name + " " + spDate.texture.width + "x" + spDate.texture.height) + " border=" + spDate.border + " rect=" + spDate.rect) + " hasBuild=" + R5Sprites.Has("build"));
            yield return WaitReal(1.2f);
            CheckLegacyHidden();
            yield return BeginRt(rtW, rtH);
            yield return WaitFrames(4);
            yield return Grab("smoke.png");
            yield return Grab("smoke_ui.png", true);
            yield return EndRt();
            Check("smoke captured", File.Exists(Path.Combine(outDir, "smoke.png")));
        }

        private IEnumerator RunRef()
        {
            yield return WaitActive();
            yield return StageTown();
            yield return WaitActive();
            CheckLegacyHidden();
            yield return BeginRt(rtW, rtH);
            yield return WaitFrames(4);
            if (ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.5f); }
            yield return WaitReal(0.3f);

            // A daily
            ui.topBar.ClosePopover();
            ui.catalog.ForceCloseImmediate();
            ui.detail.ForceCloseImmediate();
            yield return WaitFrames(4);
            SaveLayout("A_daily");
            yield return Grab("ref_A_daily.png");
            yield return Grab("layer_A_daily.png", true);
            if (ui.boundsOverlay != null)
            {
                ui.boundsOverlay.SetVisible(true);
                yield return WaitFrames(2);
                yield return Grab("ref_A_daily_bounds.png");
                ui.boundsOverlay.SetVisible(false);
                yield return WaitFrames(1);
            }

            // B catalog
            ui.catalog.Open(0);
            yield return WaitReal(0.5f);
            SaveLayout("B_catalog");
            yield return Grab("ref_B_catalog.png");
            yield return Grab("layer_B_catalog.png", true);
            if (ui.boundsOverlay != null)
            {
                ui.boundsOverlay.SetVisible(true);
                yield return WaitFrames(2);
                yield return Grab("ref_B_catalog_bounds.png");
                ui.boundsOverlay.SetVisible(false);
                yield return WaitFrames(1);
            }
            Check("catalog open", ui.catalog.IsOpen);
            ui.catalog.Close();
            yield return WaitReal(0.35f);
            Check("catalog closed", !ui.catalog.IsOpen);

            // C cafe detail
            int cafeUid = cachedCafeUid;
            if (cafeUid < 0 && R5Data.R3)
            {
                foreach (ER3Building b in R5Data.Engine.buildings)
                    if (b.bid == "cafe") { cafeUid = b.uid; break; }
            }
            Check("cafe placed uid=" + cafeUid, cafeUid >= 0);
            if (cafeUid >= 0)
            {
                BuildingInstance cafeInst = EconomyR3Runtime.Instance.InstanceForUid(cafeUid);
                if (cafeInst != null) ui.OpenDetailFor(cafeInst);
                else ui.detail.Show(cafeUid);
                yield return WaitReal(0.5f);
                Check("detail open", ui.detail.IsOpen);
                LogHierarchy("detailRoot", ui.detail.Panel != null ? ui.detail.Panel.parent as RectTransform : null, 2);
                SaveLayout("C_detail");
                yield return Grab("ref_C_cafe_detail.png");
                yield return Grab("layer_C_cafe_detail.png", true);
                if (ui.boundsOverlay != null)
                {
                    ui.boundsOverlay.SetVisible(true);
                    yield return WaitFrames(2);
                    yield return Grab("ref_C_cafe_detail_bounds.png");
                    ui.boundsOverlay.SetVisible(false);
                    yield return WaitFrames(1);
                }
                ui.detail.Close();
                yield return WaitReal(0.35f);
                Check("detail closed", !ui.detail.IsOpen);
            }

            // D courtyard-house placement (center-fixed preview, pan by injected map drag)
            BuildingData chData = R5Data.DataFor("courtyard_house", false);
            Check("courtyard data", chData != null);
            if (chData != null)
            {
                ui.catalog.Open(0);
                yield return WaitReal(0.2f);
                bool oldInject = ui.touch.InjectMode;
                ui.touch.InjectMode = true;
                ui.BeginPlacement(chData, null);
                yield return WaitReal(0.35f);
                Check("placement mode place", ui.placement.CurrentMode == R5PlacementUi.Mode.Place);
                GameManager gm = GameManager.Instance;
                Check("state building", gm != null && gm.CurrentState == GameState.Building);
                GridSystem grid = ui.Grid;
                int px = -1, py = -1;
                if (grid != null) R123FindCell(chData, 0, false, out px, out py);
                Check("placement valid cell found " + px + "," + py, px >= 0);
                if (px >= 0 && grid != null)
                {
                    var target = new Vector2Int(px, py);
                    yield return R123PanToCell(px, py, chData.width, chData.height,
                        () => ui.bm.HasPreview && ui.bm.PreviewCell == target);
                    yield return null;
                    LogPlacementDiag(px, py, chData);
                    Check("preview created", ui.bm.HasPreview);
                    Check("preview valid", ui.bm.PreviewCanBuild);
                    Check("preview centered", ui.bm.PreviewCell == R123CenterCell());
                    Debug.Log("[R5Scenario] placement cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " can=" + ui.bm.PreviewCanBuild + " label=" + ui.placement.LabelText + " reason=" + ui.placement.ReasonText);
                    SaveLayout("D_placement");
                    yield return Grab("ref_D_placement.png");
                    yield return Grab("layer_D_placement.png", true);
                    if (ui.boundsOverlay != null)
                    {
                        ui.boundsOverlay.SetVisible(true);
                        yield return WaitFrames(2);
                        yield return Grab("ref_D_placement_bounds.png");
                        ui.boundsOverlay.SetVisible(false);
                        yield return WaitFrames(1);
                    }
                    // invalid preview over fountain/plaza
                    Vector2Int plaza = FountainZone.InteriorCells[0];
                    yield return R123PanToCell(plaza.x, plaza.y, chData.width, chData.height,
                        () => ui.bm.HasPreview && ui.bm.PreviewCell == plaza, 6f);
                    yield return null;
                    Check("invalid preview rejected", ui.bm.HasPreview && !ui.bm.PreviewCanBuild);
                    Check("invalid reason shown", !string.IsNullOrEmpty(ui.placement.ReasonText));
                    Debug.Log("[R5Scenario] invalid reason=" + ui.placement.ReasonText);
                    yield return Grab("ref_D_placement_invalid.png");
                    ui.HandleBack();
                    yield return WaitReal(0.45f);
                    Check("cancel exits building state", gm.CurrentState == GameState.Normal);
                    Check("cancel returns catalog", ui.catalog.IsOpen);
                    ui.catalog.Close();
                    yield return WaitReal(0.3f);
                }
                else
                {
                    ui.FinishPlacement();
                    yield return WaitReal(0.3f);
                }
                ui.touch.InjectMode = oldInject;
            }
            yield return EndRt();
        }

        // ===== touch / interaction automation helpers

        private Vector2 CellPx(int x, int y)
        {
            GridSystem g = ui.Grid;
            Vector3 p0 = g.GetWorldPosition(x, y);
            Vector3 ex = g.GetWorldPosition(x + 1, y) - p0;
            Vector3 ey = g.GetWorldPosition(x, y + 1) - p0;
            Vector3 w = p0 + (ex + ey) * 0.5f;
            Vector3 s = cam.WorldToScreenPoint(w);
            return new Vector2(s.x, s.y);
        }

        private Vector2 WorldPx(Vector3 world)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            return new Vector2(s.x, s.y);
        }

        private bool BoundsCenter(string name, out Vector2 safeLocal)
        {
            safeLocal = Vector2.zero;
            List<KeyValuePair<string, Rect>> list = ui.CollectLayoutBounds();
            for (int i = 0; i < list.Count; i++)
                if (list[i].Key == name) { safeLocal = list[i].Value.center; return true; }
            return false;
        }

        private string UiHitName(Vector2 pos)
        {
            if (EventSystem.current == null) return null;
            var ped = new PointerEventData(EventSystem.current) { position = pos };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, hits);
            if (hits.Count == 0) return null;
            string s = hits[0].gameObject.name;
            Transform t = hits[0].gameObject.transform;
            for (int i = 0; i < 4 && t.parent != null; i++) { t = t.parent; s += "<" + t.name; }
            return s;
        }

        private bool ClickSafe(string label, Vector2 safeLocal)
        {
            return ClickPx(label, ui.SafeToScreen(safeLocal));
        }

        private bool ClickBounds(string label, string boundName)
        {
            Vector2 c;
            if (!BoundsCenter(boundName, out c)) { Debug.Log("[R5Touch] no bound " + boundName); return false; }
            return ClickSafe(label, c);
        }

        private bool ClickPx(string label, Vector2 screenPos)
        {
            if (EventSystem.current == null) return false;
            var ped = new PointerEventData(EventSystem.current) { position = screenPos, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, hits);
            if (hits.Count == 0) { Debug.Log("[R5Touch] click miss " + label); return false; }
            GameObject go = hits[0].gameObject;
            ped.pointerCurrentRaycast = hits[0];
            ped.pointerPressRaycast = hits[0];
            GameObject h = ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerClickHandler);
            Debug.Log("[R5Touch] click " + label + " -> " + go.name + " handler=" + (h != null ? h.name : "null"));
            if (h != null) R1235NoteClick();
            return h != null;
        }

        private IEnumerator UiDragSafe(string label, Vector2 fromSafe, Vector2 toSafe, int steps)
        {
            if (EventSystem.current == null) yield break;
            Vector2 from = ui.SafeToScreen(fromSafe);
            Vector2 to = ui.SafeToScreen(toSafe);
            var ped = new PointerEventData(EventSystem.current) { position = from, pressPosition = from, button = PointerEventData.InputButton.Left, dragging = true };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, hits);
            if (hits.Count == 0) { Debug.Log("[R5Touch] uidrag miss " + label); yield break; }
            GameObject go = hits[0].gameObject;
            ped.pointerDrag = go;
            ped.pointerCurrentRaycast = hits[0];
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.beginDragHandler);
            Vector2 prev = from;
            for (int i = 1; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(from, to, i / (float)steps);
                ped.position = p;
                ped.delta = p - prev;
                prev = p;
                ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.dragHandler);
                yield return null;
            }
            ped.position = to;
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.endDragHandler);
            yield return null;
            Debug.Log("[R5Touch] uidrag " + label + " on " + go.name);
        }

        private bool TopButtonLocal(int idx, out Vector2 local)
        {
            local = Vector2.zero;
            if (ui == null || ui.topBar == null) return false;
            string[] names = { "demolishBtn", "speedBtn", "settingsBtn" };
            if (idx < 0 || idx >= names.Length) return false;
            object b = R1236Field(ui.topBar, names[idx]);
            Component c = b as Component;
            RectTransform rt = c != null ? c.transform as RectTransform : b as RectTransform;
            if (rt == null) return false;
            return ui.RectCenterSafe(rt, out local);
        }

        private bool FindBlankPoint(out Vector2 px)
        {
            px = Vector2.zero;
            float W = ui.Meta.W, H = ui.Meta.H;
            Vector2[] cands =
            {
                new Vector2(0.82f * W, 0.30f * H), new Vector2(0.18f * W, 0.55f * H),
                new Vector2(0.60f * W, 0.20f * H), new Vector2(0.75f * W, 0.55f * H),
                new Vector2(0.40f * W, 0.80f * H),
            };
            for (int i = 0; i < cands.Length; i++)
            {
                Vector2 sp = ui.SafeToScreen(cands[i]);
                if (sp.x < 0 || sp.x > rtW || sp.y < 0 || sp.y > rtH) continue;
                if (ui.touch.IsOverUi(sp)) continue;
                if (ui.bm != null && ui.bm.PickBuildingAtScreen(sp) != null) continue;
                px = sp;
                return true;
            }
            return false;
        }

        private bool HasRoadEdge(ER3Engine e, int x, int y, int w, int h)
        {
            for (int xx = x - 1; xx <= x + w; xx++)
                for (int yy = y - 1; yy <= y + h; yy++)
                {
                    bool edge = xx == x - 1 || xx == x + w || yy == y - 1 || yy == y + h;
                    if (!edge) continue;
                    if (xx < 0 || yy < 0 || xx >= e.w || yy >= e.h) continue;
                    int i = yy * e.w + xx;
                    if (e.inRoot != null && i < e.inRoot.Length && e.inRoot[i]) return true;
                }
            return false;
        }

        private BuildingData FindValidCell(string bid, int nearX, int nearY, bool wantNoRoad, out int px, out int py)
        {
            px = py = -1;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingData data = R5Data.DataFor(bid, false);
            if (data == null || r3 == null) return null;
            ER3Engine e = r3.engine;
            int best = int.MaxValue;
            for (int r = 1; r <= 16 && px < 0; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        int x = nearX + dx, y = nearY + dy;
                        if (!r3.CanPlaceBuilding(data, x, y)) continue;
                        if (wantNoRoad && HasRoadEdge(e, x, y, data.width, data.height)) continue;
                        int d = dx * dx + dy * dy;
                        if (d < best) { best = d; px = x; py = y; }
                    }
            }
            return data;
        }

        private BuildingData FindValidCellUiFree(string bid, int nearX, int nearY, bool wantNoRoad, Vector2 fingerOffset, out int px, out int py)
        {
            px = py = -1;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingData data = R5Data.DataFor(bid, false);
            if (data == null || r3 == null) return null;
            ER3Engine e = r3.engine;
            int best = int.MaxValue;
            for (int r = 1; r <= 16 && px < 0; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        int x = nearX + dx, y = nearY + dy;
                        if (!r3.CanPlaceBuilding(data, x, y)) continue;
                        if (wantNoRoad && HasRoadEdge(e, x, y, data.width, data.height)) continue;
                        Vector2 fp = CellPx(x, y) - fingerOffset;
                        if (ui.touch.IsOverUi(fp)) continue;
                        int d = dx * dx + dy * dy;
                        if (d < best) { best = d; px = x; py = y; }
                    }
            }
            return data;
        }

        private int CountBuildings(string bid)
        {
            int n = 0;
            ER3Engine e = R5Data.Engine;
            if (e != null) foreach (ER3Building b in e.buildings) if (b.bid == bid) n++;
            return n;
        }

        private int CountRoads()
        {
            int n = 0;
            ER3Engine e = R5Data.Engine;
            if (e != null) foreach (ER3Building b in e.buildings) if (b.is_road) n++;
            return n;
        }

        private double FundsTol(double seconds)
        {
            double rate = 0;
            var snap = R5Data.Snapshot();
            if (snap != null) rate = (J.Num(snap, "income_per_min") + J.Num(snap, "shop_income_per_min")) / 60.0;
            return Math.Max(0.08, Math.Abs(rate) * seconds * 1.6 + 0.08);
        }

        private IEnumerator RunTouch()
        {
            yield return WaitActive();
            yield return StageTown();
            yield return WaitActive();
            yield return BeginRt(rtW, rtH);
            yield return WaitFrames(4);
            if (ui.dayIntro.Visible) { ui.dayIntro.HideImmediate(); }
            yield return WaitReal(0.35f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            GridSystem grid = ui.Grid;
            CameraController cc = ui.CameraCtrl;
            ui.touch.InjectMode = true;
            yield return F9WaitFadeClear(new Vector2(ui.Meta.W * 0.55f, ui.Meta.H * 0.30f), 6f);
            yield return WaitReal(0.15f);
            float sw = rtW, sh = rtH;
            float fingerOff = 0.085f * Screen.height;
            Vector3 savedCamPos = cam.transform.position;
            float savedOrtho = cc != null ? cc.ExternalOrthoSize : 3.75f;

            // 1) single-finger pan
            Vector2 panStart;
            bool gotPanStart = FindBlankPoint(out panStart);
            if (!gotPanStart) panStart = ui.SafeToScreen(new Vector2(ui.Meta.W * 0.55f, ui.Meta.H * 0.30f));
            Debug.Log("[R5Touch] pan start free=" + gotPanStart + " hit=" + UiHitName(panStart) + " centerHit=" + UiHitName(ui.SafeToScreen(new Vector2(ui.Meta.W * 0.55f, ui.Meta.H * 0.30f))));
            Vector2 panEnd = panStart + new Vector2(-150f, 40f);
            ui.touch.InjectDown(1, panStart);
            yield return null;
            for (int i = 1; i <= 8; i++) { ui.touch.InjectMove(1, Vector2.Lerp(panStart, panEnd, i / 8f)); yield return null; }
            ui.touch.InjectUp(1, panEnd);
            yield return WaitReal(0.12f);
            Check("touch pan drag counted", ui.touch.DragCount >= 1);
            Check("touch pan moved camera", (cam.transform.position - savedCamPos).magnitude > 0.01f);
            Check("touch pan no accidental detail", ui.touch.TapCount == 0 && !ui.detail.IsOpen && gm.CurrentState == GameState.Normal);

            // 2) pinch zoom
            float ortho0 = cc.ExternalOrthoSize;
            Vector2 pc;
            bool gotPc = FindBlankPoint(out pc);
            if (!gotPc) pc = ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.40f));
            Debug.Log("[R5Touch] pinch center free=" + gotPc + " hit=" + UiHitName(pc) + " centerHit=" + UiHitName(ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.40f))));
            ui.touch.InjectDown(2, pc + new Vector2(-140f, 0f));
            ui.touch.InjectDown(3, pc + new Vector2(140f, 0f));
            yield return null; yield return null;
            for (int i = 1; i <= 6; i++)
            {
                float d = 140f + i * 26f;
                ui.touch.InjectMove(2, pc + new Vector2(-d, 0f));
                ui.touch.InjectMove(3, pc + new Vector2(d, 0f));
                yield return null;
            }
            ui.touch.InjectUp(2, pc + new Vector2(-300f, 0f));
            ui.touch.InjectUp(3, pc + new Vector2(300f, 0f));
            yield return WaitReal(0.15f);
            Check("touch pinch counted", ui.touch.PinchCount >= 1);
            Check("touch pinch zoomed", cc.ExternalOrthoSize < ortho0 - 0.02f);
            Check("touch pinch no build/tap", ui.touch.TapCount == 0 && gm.CurrentState == GameState.Normal);
            Check("touch pointers released", ui.touch.PointerCount == 0);
            cam.transform.position = savedCamPos;
            cc.ExternalZoom(savedOrtho, null);
            yield return WaitReal(0.15f);

            // 3) multi-finger must not tap/build
            int tapsBefore = ui.touch.TapCount;
            Vector2 m1 = ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.35f));
            Vector2 m2 = m1 + new Vector2(160f, 30f);
            ui.touch.InjectDown(4, m1); yield return null;
            ui.touch.InjectDown(5, m2); yield return null;
            for (int i = 1; i <= 4; i++) { ui.touch.InjectMove(4, m1 + new Vector2(-12f * i, 0f)); ui.touch.InjectMove(5, m2 + new Vector2(-12f * i, 0f)); yield return null; }
            ui.touch.InjectUp(4, m1 + new Vector2(-48f, 0f));
            ui.touch.InjectUp(5, m2 + new Vector2(-48f, 0f));
            yield return WaitReal(0.2f);
            Check("multi-finger no tap/detail", ui.touch.TapCount == tapsBefore && !ui.detail.IsOpen && gm.CurrentState == GameState.Normal && !ui.catalog.IsOpen);
            Check("multi-finger pointers cleared", ui.touch.PointerCount == 0);
            cam.transform.position = savedCamPos;
            cc.ExternalZoom(savedOrtho, null);
            yield return WaitReal(0.12f);

            // 4) tap building opens detail; blank tap closes
            BuildingInstance tapInst = null; Vector2 tapPx = Vector2.zero; int tapUid = -1;
            foreach (ER3Building b in e.buildings)
            {
                if (b.is_road) continue;
                BuildingInstance bi = r3.InstanceForUid(b.uid);
                if (bi == null) continue;
                Renderer r = bi.GetComponent<Renderer>();
                Vector3 cw = r != null ? r.bounds.center : bi.transform.position + Vector3.up * 0.4f;
                Vector3 sp3 = cam.WorldToScreenPoint(cw);
                if (sp3.x < sw * 0.16f || sp3.x > sw * 0.72f || sp3.y < sh * 0.25f || sp3.y > sh * 0.75f) continue;
                Vector2 sp = new Vector2(sp3.x, sp3.y);
                if (ui.touch.IsOverUi(sp)) continue;
                tapInst = bi; tapPx = sp; tapUid = b.uid; break;
            }
            Check("found tappable building", tapInst != null);
            tapsBefore = ui.touch.TapCount;
            if (tapInst != null)
            {
                ui.touch.InjectDown(6, tapPx); yield return null; yield return null;
                ui.touch.InjectUp(6, tapPx); yield return WaitReal(0.45f);
                Check("tap building opens detail uid=" + tapUid + " got=" + ui.detail.Uid, ui.detail.IsOpen && ui.detail.Uid == tapUid);
                Check("tap counted", ui.touch.TapCount == tapsBefore + 1);
                yield return Grab("touch_detail.png");
                Vector2 blank; bool gotBlank = FindBlankPoint(out blank);
                Check("blank point found", gotBlank);
                if (gotBlank)
                {
                    ui.touch.InjectDown(7, blank); yield return null;
                    ui.touch.InjectUp(7, blank); yield return WaitReal(0.3f);
                    Check("blank tap closes detail", !ui.detail.IsOpen);
                }
                else { ui.detail.Close(); yield return WaitReal(0.25f); }
            }

            // 5) resource breakdown popover
            Check("popover closed initially", !ui.topBar.PopoverVisible);
            ClickBounds("res-bar0", "topbar.bar0");
            yield return WaitReal(0.3f);
            Check("resource popover open", ui.topBar.PopoverVisible);
            Vector2 popLocal;
            Check("resource popover bounds", BoundsCenter("topbar.popover", out popLocal));
            yield return Grab("touch_popover.png");
            {
                Vector2 blank; if (FindBlankPoint(out blank))
                {
                    ui.touch.InjectDown(8, blank); yield return null;
                    ui.touch.InjectUp(8, blank); yield return WaitReal(0.25f);
                }
            }
            Check("blank tap closes popover", !ui.topBar.PopoverVisible);

            // 6) speed & pause
            Vector2 speedLocal = Vector2.zero, pauseLocal = Vector2.zero, settingsLocal = Vector2.zero;
            TopButtonLocal(0, out speedLocal);
            TopButtonLocal(1, out pauseLocal);
            TopButtonLocal(2, out settingsLocal);
            ClickSafe("speed", speedLocal);
            yield return WaitReal(0.15f);
            Check("speed 2x", ui.SpeedIndex == 1 && Mathf.Approximately(Time.timeScale, 2f));
            ClickSafe("speed", speedLocal);
            yield return WaitReal(0.15f);
            Check("speed 3x", ui.SpeedIndex == 2 && Mathf.Approximately(Time.timeScale, 3f));
            ClickSafe("speed", speedLocal);
            yield return WaitReal(0.15f);
            Check("speed back 1x", ui.SpeedIndex == 0 && Mathf.Approximately(Time.timeScale, 1f));
            ClickSafe("pause", pauseLocal);
            yield return WaitReal(0.2f);
            Check("pause state", ui.PausedNow && Time.timeScale == 0f);
            {
                Vector2 mapPx = ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.35f));
                int tb = ui.touch.TapCount;
                ui.touch.InjectDown(9, mapPx); yield return null;
                ui.touch.InjectUp(9, mapPx); yield return WaitReal(0.15f);
                Check("pause overlay blocks map", ui.touch.TapCount == tb && ui.PausedNow);
            }
            ui.HandleBack();
            yield return WaitReal(0.25f);
            Check("back resumes pause", !ui.PausedNow && Mathf.Approximately(Time.timeScale, 1f));
            ClickSafe("settings", settingsLocal);
            yield return WaitReal(0.25f);
            Check("settings opens overlay", OverlayPanels.SettingsVisible);
            ui.HandleBack();
            yield return WaitReal(0.25f);
            Check("back closes settings", !OverlayPanels.SettingsVisible && !ui.PausedNow);

            // 7) touch on UI must not pass through; click build opens catalog
            Vector2 buildLocal;
            BoundsCenter("action.build", out buildLocal);
            Vector2 buildPx = ui.SafeToScreen(buildLocal);
            tapsBefore = ui.touch.TapCount;
            ui.touch.InjectDown(10, buildPx); yield return null;
            ui.touch.InjectUp(10, buildPx); yield return WaitReal(0.2f);
            Check("touch on UI no map pass-through", ui.touch.TapCount == tapsBefore && !ui.catalog.IsOpen && !ui.detail.IsOpen);
            ClickPx("build", buildPx);
            yield return WaitReal(0.45f);
            Check("build button opens catalog", ui.catalog.IsOpen);
            yield return Grab("touch_catalog.png");

            // 7b) card info entry (touch)
            Vector2 infoBtnC;
            Check("card info button present", ui.catalog.TryGetInfoBtnCenterSafe(0, out infoBtnC));
            if (ui.catalog.TryGetInfoBtnCenterSafe(0, out infoBtnC))
            {
                ClickSafe("card-info", infoBtnC);
                yield return WaitReal(0.35f);
                string itxt = ui.catalog.InfoText;
                Check("card info popup open", ui.catalog.InfoOpen && itxt.Length > 0);
                Check("card info shows effect/placement", itxt.Contains("效果：") && itxt.Contains("解锁：") && itxt.Contains("占地：") && itxt.Contains("放置："));
                yield return Grab("touch_card_info.png");
                Vector2 infoCloseC;
                if (ui.catalog.TryGetInfoCloseCenterSafe(out infoCloseC)) ClickSafe("card-info-close", infoCloseC);
                yield return WaitReal(0.3f);
                Check("card info close button", !ui.catalog.InfoOpen && ui.catalog.IsOpen);
                ui.catalog.TryGetInfoBtnCenterSafe(0, out infoBtnC);
                ClickSafe("card-info-2", infoBtnC);
                yield return WaitReal(0.3f);
                bool infoBack = ui.HandleBack();
                yield return WaitReal(0.25f);
                Check("back closes card info first", infoBack && !ui.catalog.InfoOpen && ui.catalog.IsOpen);
            }

            // 8) catalog swipe + page memory
            int pages = ui.catalog.PageCountForCurrentCat;
            Check("catalog has 2 pages for cat0 pages=" + pages, pages >= 2);
            Rect vp = new Rect();
            Check("catalog viewport rect", ui.catalog.TryGetViewportRectSafe(out vp));
            if (pages >= 2)
            {
                Vector2 fromL = new Vector2(vp.xMax - vp.width * 0.10f, vp.center.y);
                Vector2 toL = new Vector2(vp.xMin + vp.width * 0.10f, vp.center.y);
                yield return UiDragSafe("catalog-swipe", fromL, toL, 12);
                yield return WaitReal(0.55f);
                Check("swipe to page 2 got=" + ui.catalog.SelectedPage, ui.catalog.SelectedPage == 1);
                Check("swipe no state change", gm.CurrentState == GameState.Normal && !ui.detail.IsOpen);
                Vector2 tabC;
                if (ui.catalog.TryGetTabCenterSafe(1, out tabC)) ClickSafe("tab-commerce", tabC);
                yield return WaitReal(0.3f);
                Check("tab switch commerce", ui.catalog.SelectedCat == 1);
                if (ui.catalog.TryGetTabCenterSafe(0, out tabC)) ClickSafe("tab-residence", tabC);
                yield return WaitReal(0.3f);
                Check("page memory cat0", ui.catalog.SelectedCat == 0 && ui.catalog.SelectedPage == 1);
                yield return UiDragSafe("catalog-swipe-back", toL, fromL, 12);
                yield return WaitReal(0.55f);
                Check("swipe back page 1 got=" + ui.catalog.SelectedPage, ui.catalog.SelectedPage == 0);
            }

            // 9) select residence card -> centered preview -> pan map -> confirm
            ER3Building f = e.fountain;
            int cardIdx = -1; string selId = null; double selCost = 0;
            for (int i = 0; i < ui.catalog.CardCount; i++)
            {
                string cid; bool unl; double ccost;
                if (ui.catalog.TryGetCardItem(i, out cid, out unl, out ccost) && unl) { selId = cid; selCost = ccost; cardIdx = i; break; }
            }
            Vector2 cardC = Vector2.zero;
            bool gotCard = cardIdx >= 0 && ui.catalog.TryGetCardCenterSafe(cardIdx, out cardC);
            Check("unlocked card found " + selId + " cost=" + selCost, gotCard);
            ClickSafe("card-" + selId, cardC);
            yield return WaitReal(0.5f);
            Check("card click enters placement", ui.placement.CurrentMode == R5PlacementUi.Mode.Place && gm.CurrentState == GameState.Building);
            Check("catalog collapsed on select", !ui.catalog.IsOpen);
            BuildingData selData = selId != null ? R5Data.DataFor(selId, false) : null;
            int px = -1, py = -1;
            if (selData != null) R123FindCell(selData, 0, false, out px, out py);
            Check("valid cell for " + selId + " -> " + px + "," + py, px >= 0);
            if (selData != null && px >= 0)
            {
                double fundsBefore = R5Data.Funds();
                float fundsT = Time.unscaledTime;
                int countBefore = CountBuildings(selId);
                yield return R123PanToCell(px, py, selData.width, selData.height,
                    () => ui.bm.HasPreview && ui.bm.PreviewCell.x == px && ui.bm.PreviewCell.y == py);
                yield return null;
                Debug.Log("[R5Touch] preview cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y + " want=" + px + "," + py + " can=" + ui.bm.PreviewCanBuild + " reason=" + ui.bm.PreviewDenyReason);
                Check("preview on target cell", ui.bm.HasPreview && ui.bm.PreviewCell.x == px && ui.bm.PreviewCell.y == py);
                Check("preview valid", ui.bm.PreviewCanBuild && ui.placement.ConfirmVisible && ui.placement.CancelVisible);
                yield return Grab("touch_placement.png");
                Vector2 confirmC, cancelC;
                Check("confirm bounds", BoundsCenter("placement.confirm", out confirmC));
                Check("cancel bounds", BoundsCenter("placement.cancel", out cancelC));
                bool clicked = R123ClickAction("confirm");
                yield return WaitReal(0.5f);
                Check("built " + selId + " count clicked=" + clicked + " toast=" + ui.LastToast, CountBuildings(selId) == countBefore + 1);
                Check("funds charged once", Mathf.Abs((float)((R5Data.Funds() - fundsBefore) + selCost)) <= (float)FundsTol(Time.unscaledTime - fundsT) + 0.05f);
                Check("single placement exits build state", gm.CurrentState == GameState.Normal && ui.placement.CurrentMode == R5PlacementUi.Mode.None);
                bool kiraShown = false; float kw = 0f;
                while (kw < 9f)
                {
                    yield return WaitReal(0.25f);
                    kw += 0.25f;
                    string kt = ui.kira.BubbleText ?? "";
                    if (ui.kira.BubbleVisible && (kt.Contains("路网") || kt.Contains("缺粮") || kt.Contains("缺货") || kt.Contains("溢出") || kt.Contains("解锁"))) { kiraShown = true; break; }
                }
                Debug.Log("[R5Touch] kira bubble=" + ui.kira.BubbleVisible + " text=" + ui.kira.BubbleText + " hist=" + ui.kira.HistoryCount + " waited=" + kw);
                Check("kira reminder bubble shown", kiraShown);
                yield return Grab("touch_kira_warning.png");
            }
            else
            {
                ui.FinishPlacement();
                yield return WaitReal(0.3f);
            }

            // 10) illegal plaza preview -> disabled confirm -> X cancel returns catalog
            Vector2 buildC2;
            BoundsCenter("action.build", out buildC2);
            if (!ui.catalog.IsOpen) { ClickSafe("build-btn2", buildC2); yield return WaitReal(0.5f); }
            Check("catalog reopened", ui.catalog.IsOpen);
            cardIdx = -1; selId = null;
            for (int i = 0; i < ui.catalog.CardCount; i++)
            {
                string cid; bool unl; double ccost;
                if (ui.catalog.TryGetCardItem(i, out cid, out unl, out ccost) && unl) { selId = cid; selCost = ccost; cardIdx = i; break; }
            }
            if (cardIdx >= 0 && ui.catalog.TryGetCardCenterSafe(cardIdx, out cardC))
            {
                ClickSafe("card2-" + selId, cardC);
                yield return WaitReal(0.5f);
                Check("second placement entered", ui.placement.CurrentMode == R5PlacementUi.Mode.Place);
                BuildingData d2 = R5Data.DataFor(selId, false);
                Vector2Int interior = FountainZone.InteriorCells[0];
                if (d2 != null)
                    yield return R123PanToCell(interior.x, interior.y, d2.width, d2.height,
                        () => ui.bm.HasPreview && ui.bm.PreviewCell.x == interior.x && ui.bm.PreviewCell.y == interior.y, 6f);
                yield return null;
                Check("invalid preview rejected", !ui.bm.PreviewCanBuild);
                Check("invalid reason non-empty", !string.IsNullOrEmpty(ui.placement.ReasonText));
                Check("confirm not interactable on invalid", !ui.placement.ConfirmInteractable);
                int cntBefore2 = CountBuildings(selId);
                R123ClickAction("confirm");
                yield return WaitReal(0.4f);
                Check("invalid confirm does nothing", CountBuildings(selId) == cntBefore2 && gm.CurrentState == GameState.Building);
                yield return Grab("touch_invalid.png");
                R123ClickAction("cancel");
                yield return WaitReal(0.55f);
                Check("cancel exits + reopens catalog", gm.CurrentState == GameState.Normal && ui.catalog.IsOpen && ui.placement.CurrentMode == R5PlacementUi.Mode.None);
                ui.catalog.Close();
                yield return WaitReal(0.25f);
            }

            // 11) single placement never auto-continues
            if (!ui.catalog.IsOpen)
            {
                BoundsCenter("action.build", out buildC2);
                ClickSafe("build-btn3", buildC2);
                yield return WaitReal(0.45f);
            }
            cardIdx = -1; selId = null;
            for (int i = 0; i < ui.catalog.CardCount; i++)
            {
                string cid; bool unl; double ccost;
                if (ui.catalog.TryGetCardItem(i, out cid, out unl, out ccost) && unl) { selId = cid; selCost = ccost; cardIdx = i; break; }
            }
            if (cardIdx >= 0 && ui.catalog.TryGetCardCenterSafe(cardIdx, out cardC))
            {
                ClickSafe("card3-" + selId, cardC);
                yield return WaitReal(0.5f);
                BuildingData d3 = R5Data.DataFor(selId, false);
                int cx = -1, cy = -1;
                if (d3 != null) R123FindCell(d3, 0, false, out cx, out cy);
                Check("step11 cell found", cx >= 0);
                if (d3 != null && cx >= 0)
                {
                    yield return R123PanToCell(cx, cy, d3.width, d3.height,
                        () => ui.bm.HasPreview && ui.bm.PreviewCell.x == cx && ui.bm.PreviewCell.y == cy);
                    yield return null;
                    Vector2 chipTmp;
                    Check("continuous chip removed", !ui.placement.Continuous && !ui.placement.TryGetChipCenterSafe("continuous", out chipTmp));
                    int beforeCont = CountBuildings(selId);
                    R123ClickAction("confirm");
                    yield return WaitReal(0.5f);
                    Check("single confirm placed one", CountBuildings(selId) == beforeCont + 1);
                    Check("no auto continuous", gm.CurrentState == GameState.Normal && ui.placement.CurrentMode == R5PlacementUi.Mode.None && !ui.bm.InBuildMode && !ui.catalog.IsOpen);
                }
                else
                {
                    yield return R123CleanupPlacement();
                }
            }

            // 12) two-phase road: select card -> pan start -> confirm -> pan end -> confirm
            Vector2 tabRoad;
            if (!ui.catalog.IsOpen)
            {
                BoundsCenter("action.build", out buildC2);
                ClickSafe("build-btn4", buildC2);
                yield return WaitReal(0.45f);
            }
            if (ui.catalog.IsOpen && ui.catalog.TryGetTabCenterSafe(5, out tabRoad)) ClickSafe("tab-road", tabRoad);
            yield return WaitReal(0.35f);
            Check("road tab selected", ui.catalog.SelectedCat == 5);
            int roadCard = -1;
            for (int i = 0; i < ui.catalog.CardCount; i++)
            {
                string cid; bool unl; double ccost;
                if (ui.catalog.TryGetCardItem(i, out cid, out unl, out ccost) && cid == "road") { roadCard = i; selCost = ccost; break; }
            }
            Check("road card found", roadCard >= 0);
            if (roadCard >= 0)
            {
                Vector2 rc;
                ui.catalog.TryGetCardCenterSafe(roadCard, out rc);
                ClickSafe("card-road", rc);
                yield return WaitReal(0.5f);
                Check("road placement mode", ui.placement.CurrentMode == R5PlacementUi.Mode.Road && gm.CurrentState == GameState.Building);
                BuildingData roadData = R5Data.DataFor("road", false);
                Vector2Int rs = Vector2Int.zero, re = Vector2Int.zero;
                List<Vector2Int> rpath = new List<Vector2Int>();
                bool plan = roadData != null && R123FindRoadPlan(roadData, out rs, out re, out rpath);
                Check("road plan " + rs.x + "," + rs.y + " -> " + re.x + "," + re.y + " n=" + rpath.Count, plan);
                if (plan)
                {
                    int rw = Mathf.Max(1, roadData.width), rh = Mathf.Max(1, roadData.height);
                    yield return R123PanToCell(rs.x, rs.y, rw, rh,
                        () => ui.placement.RoadStartCell == rs && ui.placement.RoadPhase == R123RoadPhase.Start, 6f);
                    yield return null;
                    Check("road start centered", ui.placement.RoadStartCell == rs && ui.placement.ConfirmInteractable);
                    R123ClickAction("confirm");
                    yield return WaitReal(0.3f);
                    Check("road start locked", ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadHasStart && ui.placement.RoadStartCell == rs);
                    int roadsBefore = CountRoads();
                    double fundsBeforeRoad = R5Data.Funds();
                    double tRoad = Time.unscaledTime;
                    Vector2 dragFrom = R123RoadStartPx(rs, rw, rh);
                    Vector2 dragTo = R123FootprintCenterPx(re.x, re.y, rw, rh);
                    yield return R123InjectRoadDrag(dragFrom, dragTo - dragFrom, 68);
                    yield return WaitReal(0.2f);
                    Check("road drag endpoint", ui.placement.RoadEndCell == re);
                    int pathCount = ui.placement.RoadPathCount;
                    double roadPrice = ui.placement.RoadPrice;
                    Debug.Log("[R5Touch] road path=" + pathCount + " price=" + roadPrice + " unit=" + selCost);
                    Check("road path cells got " + pathCount + " want=" + rpath.Count, pathCount == rpath.Count);
                    Check("road price = cells x unit", Mathf.Abs((float)(roadPrice - pathCount * selCost)) < 0.01f);
                    Check("road end confirm enabled", ui.placement.ConfirmVisible && ui.placement.ConfirmInteractable);
                    yield return Grab("touch_road_drag.png");
                    R123ClickAction("confirm");
                    yield return WaitReal(0.55f);
                    double elapsedRoad = Time.unscaledTime - tRoad;
                    int roadsAdded = CountRoads() - roadsBefore;
                    Check("road placed " + roadsAdded + " segments", roadsAdded == pathCount);
                    Check("road charged once", Mathf.Abs((float)((R5Data.Funds() - fundsBeforeRoad) + pathCount * selCost)) <= (float)FundsTol(elapsedRoad) + 0.08f);
                    Check("road confirm exits", gm.CurrentState == GameState.Normal && ui.placement.CurrentMode == R5PlacementUi.Mode.None);
                }
                else
                {
                    yield return R123CleanupPlacement();
                }
            }

            // 13) move building keeps uid / economy data
            BuildingInstance moveInst = null; int moveUid = -1;
            foreach (ER3Building b in e.buildings)
            {
                if (b.is_road || b.is_gift || b.bid == "fountain") continue;
                BuildingInstance bi = r3.InstanceForUid(b.uid);
                if (bi != null) { moveInst = bi; moveUid = b.uid; break; }
            }
            Check("move target found uid=" + moveUid, moveInst != null);
            if (moveInst != null)
            {
                ER3Building mb;
                e.by_uid.TryGetValue(moveUid, out mb);
                cam.transform.position = savedCamPos;
                cc.ExternalZoom(savedOrtho, null);
                yield return WaitReal(0.25f);
                ui.OpenDetailFor(moveInst);
                yield return WaitReal(0.55f);
                Check("detail open for move", ui.detail.IsOpen && ui.detail.Uid == moveUid);
                Vector2 moveC;
                Check("move btn bounds", BoundsCenter("detail.move", out moveC));
                ClickSafe("detail-move", moveC);
                yield return WaitReal(0.55f);
                Check("move mode active", ui.bm.IsInMoveMode && !ui.detail.IsOpen);
                int tx = -1, ty = -1, bestD = int.MaxValue;
                for (int r = 2; r <= 14 && tx < 0; r++)
                {
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                            int x = mb.x + dx, y = mb.y + dy;
                            if (x == mb.x && y == mb.y) continue;
                            if (!r3.CanMoveTo(moveInst, x, y)) continue;
                            if (ui.touch.IsOverUi(CellPx(x, y))) continue;
                            int d = dx * dx + dy * dy;
                            if (d < bestD) { bestD = d; tx = x; ty = y; }
                        }
                }
                Check("move target cell " + tx + "," + ty, tx >= 0);
                if (tx >= 0)
                {
                    double fundsBeforeMove = R5Data.Funds();
                    Vector2 tpx = CellPx(tx, ty);
                    Debug.Log("[R5Touch] move pre hit=" + UiHitName(tpx) + " carrying=" + ui.bm.IsCarrying + " tpx=" + tpx.ToString("0") + " state=" + gm.CurrentState + " mode=" + ui.placement.CurrentMode);
                    ui.touch.InjectDown(40, tpx); yield return null; yield return null;
                    Debug.Log("[R5Touch] move after down target=" + ui.bm.CarriedTarget.x + "," + ui.bm.CarriedTarget.y + " can=" + ui.bm.PreviewCanBuild + " reason=" + ui.bm.PreviewDenyReason);
                    ui.touch.InjectMove(40, tpx + new Vector2(10f, 0f)); yield return null;
                    ui.touch.InjectMove(40, tpx); yield return null; yield return WaitReal(0.25f);
                    ui.touch.InjectUp(40, tpx); yield return WaitReal(0.25f);
                    Debug.Log("[R5Touch] carry target=" + ui.bm.CarriedTarget.x + "," + ui.bm.CarriedTarget.y + " want=" + tx + "," + ty + " can=" + ui.bm.PreviewCanBuild + " moved=" + ui.bm.IsCarryingMoved);
                    Check("carry target matches", ui.bm.CarriedTarget.x == tx && ui.bm.CarriedTarget.y == ty && ui.bm.PreviewCanBuild);
                    yield return Grab("touch_move.png");
                    Vector2 confirmC5;
                    BoundsCenter("placement.confirm", out confirmC5);
                    ClickSafe("confirm-move", confirmC5);
                    yield return WaitReal(0.55f);
                    ER3Building moved;
                    bool still = e.by_uid.TryGetValue(moveUid, out moved);
                    Check("move kept uid " + (still ? moved.x + "," + moved.y : "?"), still && moved.x == tx && moved.y == ty);
                    Check("move no charge", Math.Abs(R5Data.Funds() - fundsBeforeMove) <= FundsTol(1.4));
                }
                else { ui.bm.ExternalCancelCarry(); yield return WaitReal(0.25f); }
            }

            // 14) demolish modal cancel/confirm
            BuildingInstance demInst = null; int demUid = -1;
            foreach (ER3Building b in e.buildings)
            {
                if (b.is_road || b.is_gift || b.bid == "fountain" || b.uid == moveUid) continue;
                BuildingInstance bi = r3.InstanceForUid(b.uid);
                if (bi != null && bi != moveInst) { demInst = bi; demUid = b.uid; break; }
            }
            Check("demolish target uid=" + demUid, demInst != null);
            if (demInst != null)
            {
                ui.OpenDetailFor(demInst);
                yield return WaitReal(0.55f);
                Vector2 demC;
                Check("demolish btn bounds", BoundsCenter("detail.demolish", out demC));
                ClickSafe("detail-demolish", demC);
                yield return WaitReal(0.45f);
                Check("demolish modal open", ui.placement.ModalOpen && ui.placement.DemolishRefund > 0);
                yield return Grab("touch_demolish_modal.png");
                Vector2 mCancel, mOk;
                Check("modal buttons", ui.placement.TryGetModalCenterSafe(false, out mCancel) && ui.placement.TryGetModalCenterSafe(true, out mOk));
                ClickSafe("modal-cancel", mCancel);
                yield return WaitReal(0.4f);
                Check("modal cancel keeps building", !ui.placement.ModalOpen && e.by_uid.ContainsKey(demUid));
                ui.OpenDetailFor(demInst);
                yield return WaitReal(0.5f);
                BoundsCenter("detail.demolish", out demC);
                ClickSafe("detail-demolish2", demC);
                yield return WaitReal(0.45f);
                int refund = ui.placement.DemolishRefund;
                double fBeforeDem = R5Data.Funds();
                double tDem = Time.unscaledTime;
                ui.placement.TryGetModalCenterSafe(true, out mOk);
                ClickSafe("modal-ok", mOk);
                yield return WaitReal(0.55f);
                double elapsedDem = Time.unscaledTime - tDem;
                Check("demolish removed uid", !e.by_uid.ContainsKey(demUid));
                Check("demolish refund paid " + refund, Math.Abs((R5Data.Funds() - fBeforeDem) - refund) <= FundsTol(elapsedDem));
            }

            // 15) farm crop switch
            ER3Building farmB = null;
            foreach (ER3Building b in e.buildings) if (b.bid == "farm") { farmB = b; break; }
            if (farmB == null)
            {
                int fx2, fy2;
                BuildingData fd = FindValidCell("farm", f.x, f.y, false, out fx2, out fy2);
                if (fd != null && fx2 >= 0) { int fuid = TrySpawn("farm", fx2, fy2); if (fuid >= 0) e.by_uid.TryGetValue(fuid, out farmB); }
                yield return WaitReal(0.25f);
            }
            Check("farm present", farmB != null);
            if (farmB != null)
            {
                int farmUid = farmB.uid;
                for (int i = 0; i < 30 && farmB.state != 1; i++) e.Tick();
                e.EnsureComputed();
                Debug.Log("[R5Touch] farm uid=" + farmUid + " state=" + farmB.state + " crop=" + farmB.crop);
                BuildingInstance farmInst = r3.InstanceForUid(farmUid);
                ui.OpenDetailFor(farmInst);
                yield return WaitReal(0.55f);
                Check("farm detail open", ui.detail.IsOpen && ui.detail.Uid == farmUid);
                {
                    var ld = ui.detail.LastDetail;
                    Debug.Log("[R5Touch] crop dbg last=" + (ld != null ? ("bid=" + J.Str(ld, "bid") + " state=" + J.Int(ld, "state", -1) + " crop=" + J.Str(ld, "crop", "?") + " crops=" + (J.Arr(ld, "crops") != null ? J.Arr(ld, "crops").Count : -1)) : "null") + " legacy=" + ui.detail.IsLegacy + " child0=" + (ui.detail.TryGetCropCenterSafe(0, out Vector2 cc0, out string cid0) ? cid0 + "@" + cc0.ToString("0") : "none"));
                }
                ER3Building fcur;
                e.by_uid.TryGetValue(farmUid, out fcur);
                string curCrop = fcur != null ? fcur.crop : null;
                int cropIdx = -1; Vector2 cropC = Vector2.zero; string targetCrop = null;
                for (int i = 0; i < 4; i++)
                {
                    Vector2 c2; string cid2;
                    if (ui.detail.TryGetCropCenterSafe(i, out c2, out cid2) && cid2 != curCrop) { cropIdx = i; cropC = c2; targetCrop = cid2; break; }
                }
                Check("crop option found " + targetCrop, cropIdx >= 0);
                if (cropIdx >= 0)
                {
                    yield return Grab("touch_farm_detail.png");
                    ClickSafe("crop-" + targetCrop, cropC);
                    yield return WaitReal(0.5f);
                    ER3Building farmAfter;
                    e.by_uid.TryGetValue(farmUid, out farmAfter);
                    Check("crop switched to " + targetCrop, farmAfter != null && farmAfter.crop == targetCrop);
                    Check("crop switch toast", (ui.LastToast ?? "").Contains("改种"));
                    Check("crop next_yield set", farmAfter != null && farmAfter.next_yield > 0);
                }
                ui.detail.Close();
                yield return WaitReal(0.35f);
            }

            // 16) kira panel + history
            Vector2 kiraC;
            if (BoundsCenter("kira.avatar", out kiraC))
            {
                ClickSafe("kira-avatar", kiraC);
                yield return WaitReal(0.4f);
                Check("kira panel open", ui.kira.PanelOpen);
                Check("kira history recorded", ui.kira.HistoryCount > 0);
                yield return Grab("touch_kira_panel.png");
                ui.HandleBack();
                yield return WaitReal(0.35f);
                Check("back closes kira panel", !ui.kira.PanelOpen);
            }

            // 17) back priority chain
            if (moveInst != null)
            {
                ui.OpenDetailFor(moveInst);
                yield return WaitReal(0.35f);
                ui.catalog.Open(0);
                yield return WaitReal(0.35f);
                ui.HandleBack();
                yield return WaitReal(0.3f);
                Check("back closes detail before catalog", !ui.detail.IsOpen && ui.catalog.IsOpen);
                ui.HandleBack();
                yield return WaitReal(0.35f);
                Check("back closes catalog", !ui.catalog.IsOpen);
            }
            ui.HandleBack();
            yield return WaitReal(0.35f);
            Check("back opens pause", ui.PausedNow);
            ui.HandleBack();
            yield return WaitReal(0.3f);
            Check("back resumes", !ui.PausedNow);

            // 18) interrupted touch state resets cleanly
            Vector2 mapPx2 = ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.35f));
            ui.touch.InjectDown(50, mapPx2); yield return null;
            ui.touch.InjectMove(50, mapPx2 + new Vector2(-40f, 10f)); yield return null;
            Check("pointer tracked", ui.touch.PointerTracking);
            ui.touch.ResetAll();
            yield return WaitReal(0.2f);
            Check("reset clears pointers", !ui.touch.PointerTracking && ui.touch.PointerCount == 0);
            int tb2 = ui.touch.TapCount;
            Vector2 blank2;
            if (FindBlankPoint(out blank2))
            {
                ui.touch.InjectDown(51, blank2); yield return null;
                ui.touch.InjectUp(51, blank2); yield return WaitReal(0.3f);
                Check("input works after reset", ui.touch.TapCount == tb2 + 1);
            }
            Check("all pointers released at end", ui.touch.PointerCount == 0);

            cam.transform.position = savedCamPos;
            cc.ExternalZoom(savedOrtho, null);
            yield return EndRt();
            ui.touch.InjectMode = false;
        }

        // ===== resolution / safe-area matrix

        private IEnumerator RunRes()
        {
            yield return WaitActive();
            yield return StageTown();
            yield return WaitActive();
            int[][] sizes =
            {
                new[] { 1280, 720 }, new[] { 1920, 1080 }, new[] { 2160, 1080 },
                new[] { 2340, 1080 }, new[] { 2400, 1080 }, new[] { 2520, 1080 }, new[] { 2048, 1536 },
            };
            string customSizes = ArgOf(Environment.GetCommandLineArgs(), "-r5ressizes");
            if (!string.IsNullOrEmpty(customSizes))
            {
                var custom = new List<int[]>();
                foreach (string part in customSizes.Split(','))
                {
                    string[] wh = part.Trim().ToLowerInvariant().Split('x');
                    if (wh.Length == 2 && int.TryParse(wh[0], out int cw) && int.TryParse(wh[1], out int ch) && cw > 0 && ch > 0)
                        custom.Add(new[] { cw, ch });
                }
                if (custom.Count > 0) sizes = custom.ToArray();
            }
            foreach (int[] sz in sizes)
            {
                R5SafeArea.TestOverride = null;
                yield return CaptureSize(sz[0], sz[1], "res_" + sz[0] + "x" + sz[1]);
            }
            // safe-area presets at 2340x1080: notch left/right, punch-hole, bottom gesture
            Rect[] presets =
            {
                Rect.MinMaxRect(0.035f, 0f, 0.965f, 1f),
                Rect.MinMaxRect(0f, 0.03f, 1f, 0.965f),
                Rect.MinMaxRect(0.02f, 0.045f, 0.98f, 1f),
            };
            string[] names = { "safe_notch_lr", "safe_gesture_bottom", "safe_mixed" };
            for (int i = 0; i < presets.Length; i++)
            {
                R5SafeArea.TestOverride = presets[i];
                yield return CaptureSize(2340, 1080, names[i]);
            }
            R5SafeArea.TestOverride = null;
            if (ui != null) ui.ForceRelayout();
            Check("res captures", true);
        }

        private IEnumerator CaptureSize(int w, int h, string tag)
        {
            yield return BeginRt(w, h);
            yield return WaitFrames(3);
            bool day = ui.dayIntro.Visible;
            if (day) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            SaveLayout(tag);
            yield return Grab(tag + "_daily.png");
            ui.catalog.Open(0);
            yield return WaitReal(0.45f);
            SaveLayout(tag + "_catalog");
            yield return Grab(tag + "_catalog.png");
            ui.catalog.Close();
            yield return WaitReal(0.3f);
            yield return EndRt();
        }
    }
}
