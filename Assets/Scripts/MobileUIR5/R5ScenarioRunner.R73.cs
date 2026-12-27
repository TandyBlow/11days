using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Day10R7;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // r7_r73: R7.3 opening with aligned house states + dynamic gaze framing; r7_r73_gallery: 20 houses x 7 states in-game capture.
    public partial class R5ScenarioRunner
    {
        static readonly string[] R73States = { "base", "warn", "hit1", "leak1", "hit2", "leak2", "open" };

        private IEnumerator RunR73()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            string[] args = Environment.GetCommandLineArgs();
            bool shots = ArgOf(args, "-r72shots") != null;
            float holdAfter = 15f;
            string hs = ArgOf(args, "-r72hold");
            if (hs != null && float.TryParse(hs, NumberStyles.Float, CultureInfo.InvariantCulture, out float hv)) holdAfter = Mathf.Max(0f, hv);
            float t0 = Time.unscaledTime;
            yield return T7ContinueFromMenu();
            GameManager gm = GameManager.Instance;
            Check("r73 runtime ready", gm != null, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "null");
            for (int g = 0; g < 6 && ui != null && ui.Active && ui.SpeedIndex != 0 && !ui.PausedNow; g++) { ui.CycleSpeed(); yield return null; }
            float w0 = Time.unscaledTime;
            R7BattleController c = null;
            bool sawDay9End = false;
            while (Time.unscaledTime - w0 < 180f)
            {
                yield return null;
                if (gm == null) break;
                if (ui != null && ui.Active && ui.dayIntro.Visible && ui.dayIntro.Elapsed > 0.28f) ui.dayIntro.Skip();
                if (gm.day >= 10 || gm.CurrentState == GameState.Finale) sawDay9End = true;
                if ((c = R7BattleController.Instance) != null && c.opening != null) break;
            }
            Check("r73 day9 ended into opening", sawDay9End && c != null && c.opening != null,
                "day=" + (gm != null ? gm.day : -1) + " state=" + (gm != null ? gm.CurrentState.ToString() : "-") + " ctrl=" + (c != null));
            if (c == null || c.opening == null) { WriteR73Report(null, null); yield break; }

            string lastPhase = "", lastFocusTag = "";
            int shotIdx = 0;
            bool sawBlackout = false, sawExplore = false, sawLocked = false, sawPush = false, sawFreeze = false;
            bool sawCuts = false, sawSeal = false, sawPullout = false, sawAllred = false, sawBlack = false, sawStreet = false;
            bool shotWarn = false, shotHit1 = false, shotLeak1 = false, shotHit2 = false, shotLeak2 = false;
            bool shotStreetBack = false, shotStreetSide = false, shotStreetFront = false, shotStreetWide = false, shotStreetIsland2 = false;
            bool shotPullMid = false, shotCut = false;
            int cutShots = 0;
            var stateSeq = new List<string>();
            var stateLog = new List<string>();
            R7OpeningDirector op0 = c.opening;
            var initRep = op0.Report();
            string initialFocusMode = initRep.ContainsKey("focusMode") ? (string)initRep["focusMode"] : "";
            while (c.opening != null && c.opening.Active && Time.unscaledTime - t0 < 260f)
            {
                yield return null;
                R7OpeningDirector op = c.opening;
                if (op == null) break;
                string ph = op.Phase;
                string fs = op.FocusState, fp = op.FocusPendingState;
                string tag = fs + (fp.Length > 0 ? ">" + fp : "");
                if (tag != lastFocusTag)
                {
                    lastFocusTag = tag;
                    if (stateSeq.Count == 0 || stateSeq[stateSeq.Count - 1] != fs)
                    {
                        stateSeq.Add(fs);
                        stateLog.Add(fs + "@" + (ph == "freeze" ? "f" + op.FreezeTime.ToString("0.00", CultureInfo.InvariantCulture) : op.Clock.ToString("0.00", CultureInfo.InvariantCulture)));
                    }
                }
                if (ph != lastPhase)
                {
                    if (ph == "blackout") sawBlackout = true;
                    if (ph == "explore") sawExplore = true;
                    if (ph == "locked") sawLocked = true;
                    if (ph == "push") sawPush = true;
                    if (ph == "freeze") sawFreeze = true;
                    if (ph == "cuts") sawCuts = true;
                    if (ph == "seal") sawSeal = true;
                    if (ph == "pullout") sawPullout = true;
                    if (ph == "allred") sawAllred = true;
                    if (ph == "black") sawBlack = true;
                    if (ph == "street") sawStreet = true;
                    Debug.Log("[R73Scenario] phase " + lastPhase + " -> " + ph + " t=" + op.Clock.ToString("0.00", CultureInfo.InvariantCulture) + " focusState=" + fs);
                    lastPhase = ph;
                }
                if (shots && ph == "freeze")
                {
                    float ft = op.FreezeTime;
                    if (!shotWarn && ft >= 5.6f) { shotWarn = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_warn.png"); }
                    if (!shotHit1 && fs == "hit1" && shotWarn) { shotHit1 = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_hit1.png"); }
                    if (!shotLeak1 && shotWarn && ft >= 8.35f) { shotLeak1 = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_leak1.png"); }
                    if (!shotHit2 && fs == "hit2" && shotLeak1) { shotHit2 = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_hit2.png"); }
                    if (!shotLeak2 && shotLeak1 && ft >= 9.85f) { shotLeak2 = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_leak2.png"); }
                }
                if (shots && ph == "cuts" && !shotCut)
                {
                    yield return WaitReal(0.2f);
                    shotCut = true;
                    yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_open.png");
                }
                if (shots && ph == "pullout" && !shotPullMid)
                {
                    yield return WaitReal(1.9f);
                    shotPullMid = true;
                    yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_flood.png");
                }
                if (shots && ph == "street")
                {
                    float st = op.StreetTime;
                    if (!shotStreetBack && st >= 0.7f) { shotStreetBack = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_gaze_back.png"); }
                    if (!shotStreetSide && st >= 2.18f && st < 2.6f) { shotStreetSide = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_gaze_turn.png"); }
                    if (!shotStreetFront && st >= 2.9f && st < 3.5f) { shotStreetFront = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_gaze_front.png"); }
                    float[] cutAt = { 3.62f, 4.45f, 5.10f, 5.58f, 5.92f, 6.13f };
                    if (cutShots < 6 && st >= cutAt[cutShots] && st < cutAt[cutShots] + 0.35f)
                    {
                        string cn = "r73_" + (++shotIdx).ToString("00") + "_gaze_cut" + (cutShots + 1) + ".png";
                        cutShots++;
                        yield return R72Shot(cn);
                    }
                    if (!shotStreetWide && st >= 6.55f && st < 7.5f) { shotStreetWide = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_gaze_island.png"); }
                    if (!shotStreetIsland2 && st >= 8.7f && st < 9.15f) { shotStreetIsland2 = true; yield return R72Shot("r73_" + (++shotIdx).ToString("00") + "_gaze_island2.png"); }
                }
            }
            float handoverAt = Time.unscaledTime;
            R7OpeningDirector opr = c.opening;
            Dictionary<string, object> opRep = opr != null ? opr.Report() : null;
            Check("r73 opening handover", c.opening != null && !c.opening.Active,
                "active=" + (c.opening != null && c.opening.Active) + " phase=" + (c.opening != null ? c.opening.Phase : "null") + " real=" + Math.Round(Time.unscaledTime - t0, 1));
            Check("r73 phase chain", sawBlackout && sawExplore && sawFreeze && sawPullout && sawAllred && sawBlack && sawStreet,
                "blackout=" + sawBlackout + " explore=" + sawExplore + " locked=" + sawLocked + " push=" + sawPush + " freeze=" + sawFreeze
                + " cuts=" + sawCuts + " seal=" + sawSeal + " pullout=" + sawPullout + " allred=" + sawAllred + " black=" + sawBlack + " street=" + sawStreet);
            Check("r73 focus layer r73", initialFocusMode == "r73", "mode=" + initialFocusMode);
            Check("r73 hud restored", c.hud != null && !c.hud.OpeningLayoutActive && c.hud.Visible, "openingLayout=" + (c.hud != null && c.hud.OpeningLayoutActive));
            bool sawWarn = stateSeq.Contains("warn"), sawHit1 = stateSeq.Contains("hit1"), sawLeak1 = stateSeq.Contains("leak1");
            bool sawHit2 = stateSeq.Contains("hit2"), sawLeak2 = stateSeq.Contains("leak2"), sawOpen = stateSeq.Contains("open");
            bool ordered = sawWarn && sawHit1 && sawLeak1 && sawHit2 && sawLeak2
                && stateSeq.IndexOf("warn") < stateSeq.IndexOf("hit1") && stateSeq.IndexOf("hit1") < stateSeq.IndexOf("leak1")
                && stateSeq.IndexOf("leak1") < stateSeq.IndexOf("hit2") && stateSeq.IndexOf("hit2") < stateSeq.IndexOf("leak2");
            // 海洋之心：琪拉封印时状态回落为空
            bool openTail = sawOpen && stateSeq.IndexOf("leak2") < stateSeq.IndexOf("open");
            bool sealTail = R7Day10Flow.KiraAllowed && sawSeal && stateSeq.IndexOf("") > stateSeq.IndexOf("leak2");
            Check("r73 focus state chain", ordered && (openTail || sealTail), "seq=" + string.Join(",", stateSeq.ToArray()) + " log=" + string.Join(" ", stateLog.ToArray()));
            object pdam = opRep != null && opRep.ContainsKey("prewarmDamage") ? opRep["prewarmDamage"] : null;
            Check("r73 opening zero damage", pdam is int && (int)pdam == 0, "prewarmDamage=" + pdam);
            int layersR73 = opRep != null && opRep.ContainsKey("layersR73") ? Convert.ToInt32(opRep["layersR73"]) : -1;
            Check("r73 layers aligned", layersR73 > 0, "r73=" + layersR73 + " fallback=" + (opRep != null && opRep.ContainsKey("layersR72Fallback") ? opRep["layersR72Fallback"] : "?"));
            bool allInside = opRep != null && opRep.ContainsKey("islandAllInside") && (bool)opRep["islandAllInside"];
            int fitN = opRep != null && opRep.ContainsKey("islandFitN") ? Convert.ToInt32(opRep["islandFitN"]) : 0;
            int crowdShown = opRep != null && opRep.ContainsKey("crowdShown") ? Convert.ToInt32(opRep["crowdShown"]) : 0;
            Check("r73 gaze all residents inside", allInside && fitN == crowdShown && crowdShown > 0, "inside=" + allInside + " fitN=" + fitN + " shown=" + crowdShown);
            double minPad = -1; string padsStr = "";
            if (opRep != null && opRep.ContainsKey("islandPads") && opRep["islandPads"] is List<object>)
            {
                var pads = (List<object>)opRep["islandPads"];
                if (pads.Count == 4)
                {
                    minPad = double.MaxValue;
                    for (int i = 0; i < 4; i++) { double p = Convert.ToDouble(pads[i]); if (p < minPad) minPad = p; }
                    padsStr = Convert.ToDouble(pads[0]).ToString("0.000") + "," + Convert.ToDouble(pads[1]).ToString("0.000") + "," + Convert.ToDouble(pads[2]).ToString("0.000") + "," + Convert.ToDouble(pads[3]).ToString("0.000");
                }
            }
            Check("r73 gaze margin ~8pct", minPad >= 0.075, "minPad=" + minPad.ToString("0.000") + " pads=" + padsStr + " margin=" + (opRep != null && opRep.ContainsKey("islandMargin") ? opRep["islandMargin"] : "?"));
            double aspectReport = opRep != null && opRep.ContainsKey("islandAspect") ? Convert.ToDouble(opRep["islandAspect"]) : 0;
            Check("r73 gaze aspect matches window", Math.Abs(aspectReport - (double)Screen.width / Math.Max(1, Screen.height)) < 0.02,
                "report=" + aspectReport.ToString("0.000") + " screen=" + Screen.width + "x" + Screen.height);
            double simAtHandover = c.sim != null ? c.sim.now : 0;
            yield return WaitReal(holdAfter);
            double simAfter = c.sim != null ? c.sim.now : 0;
            Check("r73 battle runs after handover", simAfter > simAtHandover + holdAfter * 0.5,
                "simHandover=" + Math.Round(simAtHandover, 2) + " simAfter=" + Math.Round(simAfter, 2) + " real=" + holdAfter);
            int resViews = c.world != null ? c.world.ActiveResidentViews : 0;
            Check("r73 residents alive after hold", resViews > 0, "views=" + resViews);
            if (R7Day10Flow.KiraAllowed)
            {
                Check("r73 heart branch kira allowed", true, "kiraCasts=" + (c.sim != null ? c.sim.kiraCasts : -1));
            }
            else
            {
                Check("r73 no-heart kira zero casts", c.sim == null || (c.sim.kiraCasts == 0 && c.sim.kiraRescued == 0),
                    "casts=" + (c.sim != null ? c.sim.kiraCasts : -1) + " rescued=" + (c.sim != null ? c.sim.kiraRescued : -1));
            }
            if (shots) yield return R72Shot("r73_battle_plus.png");
            WriteR73Report(opRep, new Dictionary<string, object>
            {
                ["kiraAllowed"] = R7Day10Flow.KiraAllowed,
                ["simAtHandover"] = Math.Round(simAtHandover, 2),
                ["simAfterHold"] = Math.Round(simAfter, 2),
                ["resViews"] = resViews,
                ["stateSeq"] = stateSeq,
                ["stateLog"] = stateLog,
                ["screen"] = Screen.width + "x" + Screen.height,
                ["sawLocked"] = sawLocked, ["sawPush"] = sawPush, ["sawCuts"] = sawCuts, ["sawSeal"] = sawSeal,
                ["elapsed"] = Math.Round(Time.unscaledTime - t0, 1),
            });
            yield return WaitReal(0.3f);
        }

        private void WriteR73Report(Dictionary<string, object> openingRep, Dictionary<string, object> extra)
        {
            var rep = new Dictionary<string, object>
            {
                ["scenario"] = "r7_r73",
                ["opening"] = openingRep,
                ["extra"] = extra,
                ["checks"] = new List<string>(checks),
            };
            try
            {
                Directory.CreateDirectory(outDir);
                File.WriteAllText(Path.Combine(outDir, "r73_report.json"), ER3Json.Write(rep, true), new UTF8Encoding(false));
            }
            catch (Exception ex) { Debug.LogError("[R73Scenario] report write failed: " + ex.Message); }
        }

        // ============================================================ gallery: real prefabs + R73 layers, raw camera captures

        private class GalHouse
        {
            public string key;
            public GameObject go;
            public R73HouseLayer layer;
            public Vector3 pos;
        }

        private readonly List<GalHouse> galHouses = new List<GalHouse>();
        private R72Art galArt;
        private GameObject galRoot;
        private Camera galCam;

        private static void R73ApplyNight()
        {
            Shader.SetGlobalColor("_DayLightTint", new Color(0.36f, 0.46f, 0.78f, 1f));
            Shader.SetGlobalColor("_DayRimColor", new Color(0.35f, 0.55f, 1f, 1f));
            Shader.SetGlobalFloat("_DayRimStrength", 0.10f);
            Shader.SetGlobalFloat("_R41SunStrength", 0.10f);
            Shader.SetGlobalColor("_R41SunColor", new Color(0.42f, 0.58f, 0.95f, 1f));
            Shader.SetGlobalFloat("_R41Night", 0.85f);
            WindowGlow.GlobalStrength = 0.85f;
            if (DayLighting.IslandSr != null)
            {
                Color b = DayLighting.IslandBaseColor;
                DayLighting.IslandSr.color = new Color(b.r * 0.34f, b.g * 0.44f, b.b * 0.68f, b.a);
            }
            if (DayLighting.OceanSr != null)
            {
                Color b = DayLighting.OceanBaseColor;
                DayLighting.OceanSr.color = new Color(b.r * 0.24f, b.g * 0.34f, b.b * 0.62f, b.a);
            }
        }

        private GameObject R73GalleryPrefab(string key)
        {
            if (key.StartsWith("r59_", StringComparison.Ordinal)) return Resources.Load<GameObject>("R59/Prefabs/" + key);
            switch (key)
            {
                case "base_r54_blue_house": return Resources.Load<GameObject>("R54/Prefabs/r54_blue_house_6x6");
                case "base_r54_green_house": return Resources.Load<GameObject>("R54/Prefabs/r54_green_house_6x6");
                case "base_r54_garden_house": return Resources.Load<GameObject>("R54/Prefabs/r54_garden_house_8x8");
                case "base_r53_warp04": return Resources.Load<GameObject>("R53/Prefabs/r53_warp04_8x8");
                case "base_ta_resident_02": return R73PrefabByName("stilt_house");
                case "base_ta_resident_03": return R73PrefabByName("stone_house");
                case "base_ta_resident_04": return R73PrefabByName("row_house");
            }
            return null;
        }

        private GameObject R73PrefabByName(string buildingName)
        {
            BuildingDatabase db = EconomyR3Mode.Database;
            if (db != null && db.allBuildings != null)
            {
                for (int i = 0; i < db.allBuildings.Count; i++)
                {
                    BuildingData b = db.allBuildings[i];
                    if (b != null && b.name == buildingName && b.prefab != null) return b.prefab;
                }
            }
            return null;
        }

        private void R73GalDispose()
        {
            for (int i = 0; i < galHouses.Count; i++)
            {
                if (galHouses[i].layer != null) galHouses[i].layer.Dispose();
                if (galHouses[i].go != null) Destroy(galHouses[i].go);
            }
            galHouses.Clear();
            if (galRoot != null) { Destroy(galRoot); galRoot = null; }
        }

        private int R73GalBuild(List<string> keys, bool sw, Vector3 origin, int cols, float stepX, float stepY, out List<string> missing)
        {
            missing = new List<string>();
            galRoot = new GameObject("[R73Gallery]");
            int made = 0;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                GameObject prefab = R73GalleryPrefab(key);
                if (prefab == null) { missing.Add(key); continue; }
                int col = i % cols, row = i / cols;
                Vector3 pos = new Vector3(origin.x + col * stepX, origin.y - row * stepY, 0f);
                GameObject go = Instantiate(prefab, pos, Quaternion.identity, galRoot.transform);
                IsometricSorter sorter = go.GetComponent<IsometricSorter>();
                if (sorter != null) sorter.enabled = false;
                R56Storefront st = go.GetComponent<R56Storefront>();
                if (st != null && st.R59Mode && sw) st.SetOrientation(1);
                int baseOrder = 100 + row * 50 + col * 5;
                SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
                if (sr != null) { sr.sortingLayerName = "Building"; sr.sortingOrder = baseOrder; }
                var layer = new R73HouseLayer(galArt, 1000 + i, key, sw ? "SW" : "SE", pos, baseOrder, galRoot.transform);
                galHouses.Add(new GalHouse { key = key, go = go, layer = layer, pos = pos });
                made++;
            }
            return made;
        }

        private void GalIsolate(GalHouse only)
        {
            for (int i = 0; i < galHouses.Count; i++)
            {
                bool on = only == null || galHouses[i] == only;
                if (galHouses[i].go != null) galHouses[i].go.SetActive(on);
                if (galHouses[i].layer != null) galHouses[i].layer.SetRootVisible(on);
            }
        }

        private IEnumerator R73GalCapture(string fileName, Vector3 camPos, float size, float aspect, int w, int h)
        {
            string path = Path.Combine(outDir, fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            galCam.transform.position = new Vector3(camPos.x, camPos.y, -10f);
            galCam.orthographicSize = size;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = RenderTexture.active;
            galCam.targetTexture = rt;
            galCam.aspect = aspect;
            yield return new WaitForEndOfFrame();
            galCam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            galCam.targetTexture = null;
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(tex);
            yield return null;
        }

        private IEnumerator RunR73Gallery()
        {
            Application.runInBackground = true;
            yield return null;
            yield return null;
            R73ApplyNight();
            galArt = new R72Art();
            Check("r73 gallery flow art", galArt.Loaded, "error=" + galArt.LoadError);
            if (!galArt.Loaded) yield break;
            R73Library lib = R73Library.Instance;
            var idxKeys = new List<KeyValuePair<int, string>>();
            foreach (var kv in lib.houses) idxKeys.Add(new KeyValuePair<int, string>(kv.Value.idx, kv.Key));
            idxKeys.Sort((a, b) => a.Key.CompareTo(b.Key));
            var seKeys = new List<string>();
            foreach (var kv in idxKeys) seKeys.Add(kv.Value);
            var swKeys = new List<string>();
            foreach (string k in seKeys) if (k.StartsWith("r59_", StringComparison.Ordinal)) swKeys.Add(k);
            Check("r73 gallery library 23", seKeys.Count == 23 && swKeys.Count == 16, "se=" + seKeys.Count + " sw=" + swKeys.Count);

            GameObject cgo = new GameObject("[R73GalleryCam]");
            galCam = cgo.AddComponent<Camera>();
            galCam.orthographic = true;
            galCam.clearFlags = CameraClearFlags.SolidColor;
            galCam.backgroundColor = new Color(0.10f, 0.11f, 0.17f, 1f);
            galCam.nearClipPlane = 0.1f; galCam.farClipPlane = 100f;
            galCam.allowHDR = false; galCam.allowMSAA = false; galCam.enabled = false;
            galCam.gameObject.AddComponent<R72NightGrade>().strength = 1f;

            const int cols = 5;
            const float stepX = 3.2f, stepY = 4.4f;
            float aspect = 16f / 9f;

            // SE pass: 20 houses
            Vector3 origin = new Vector3(2000f, 2000f, 0f);
            List<string> missing;
            int made = R73GalBuild(seKeys, false, origin, cols, stepX, stepY, out missing);
            Check("r73 gallery se prefabs", made == 23, "made=" + made + " missing=" + string.Join(",", missing.ToArray()));
            int rows = Mathf.CeilToInt(Mathf.Max(1, galHouses.Count) / (float)cols);
            float pairH = (stepY + 2.4f) * 0.5f;
            float fitW = ((cols - 1) * stepX + 3.3f) * 0.5f / aspect;
            float rowsSize = Mathf.Max(fitW, pairH);
            for (int si = 0; si < R73States.Length; si++)
            {
                string state = R73States[si];
                for (int i = 0; i < galHouses.Count; i++) galHouses[i].layer.ShowStateDirect(state);
                for (int p = 0; p * 2 < rows; p++)
                {
                    int r0 = p * 2;
                    float cy = origin.y - (r0 + 0.5f) * stepY + 1.05f;
                    yield return R73GalCapture("gal/se/rows/" + state + "_p" + p + ".png", new Vector3(origin.x + (cols - 1) * stepX * 0.5f, cy, 0f), rowsSize, aspect, 1920, 1080);
                }
            }
            // SE closeups: all 20 designs
            for (int gi = 0; gi < galHouses.Count; gi++)
            {
                GalHouse gh = galHouses[gi];
                GalIsolate(gh);
                for (int si = 0; si < R73States.Length; si++)
                {
                    string state = R73States[si];
                    for (int i = 0; i < galHouses.Count; i++) galHouses[i].layer.ShowStateDirect(state);
                    yield return R73GalCapture("gal/se/close/" + gh.key + "/" + state + ".png", new Vector3(gh.pos.x, gh.pos.y + 1.05f, 0f), 1.55f, aspect, 1600, 900);
                }
                GalIsolate(null);
            }
            R73GalDispose();

            // SW pass: 16 r59 houses mirrored
            Vector3 originSw = new Vector3(2100f, 2000f, 0f);
            made = R73GalBuild(swKeys, true, originSw, cols, stepX, stepY, out missing);
            Check("r73 gallery sw prefabs", made == 16, "made=" + made + " missing=" + string.Join(",", missing.ToArray()));
            rows = Mathf.CeilToInt(Mathf.Max(1, galHouses.Count) / (float)cols);
            for (int si = 0; si < R73States.Length; si++)
            {
                string state = R73States[si];
                for (int i = 0; i < galHouses.Count; i++) galHouses[i].layer.ShowStateDirect(state);
                for (int p = 0; p * 2 < rows; p++)
                {
                    int r0 = p * 2;
                    float cy = originSw.y - (r0 + 0.5f) * stepY + 1.05f;
                    yield return R73GalCapture("gal/sw/rows/" + state + "_p" + p + ".png", new Vector3(originSw.x + (cols - 1) * stepX * 0.5f, cy, 0f), rowsSize, aspect, 1920, 1080);
                }
            }
            for (int gi = 0; gi < galHouses.Count; gi++)
            {
                GalHouse gh = galHouses[gi];
                GalIsolate(gh);
                for (int si = 0; si < R73States.Length; si++)
                {
                    string state = R73States[si];
                    for (int i = 0; i < galHouses.Count; i++) galHouses[i].layer.ShowStateDirect(state);
                    yield return R73GalCapture("gal/sw/close/" + gh.key + "/" + state + ".png", new Vector3(gh.pos.x, gh.pos.y + 1.05f, 0f), 1.55f, aspect, 1600, 900);
                }
                GalIsolate(null);
            }
            R73GalDispose();
            if (galArt != null) { galArt.Dispose(); galArt = null; }
            Check("r73 gallery captures", true, "states=" + R73States.Length + " houses=23+16 closeups=" + (23 + 16));
            var rep = new Dictionary<string, object>
            {
                ["scenario"] = "r7_r73_gallery",
                ["states"] = new List<string>(R73States),
                ["seKeys"] = seKeys,
                ["swKeys"] = swKeys,
                ["checks"] = new List<string>(checks),
            };
            try { Directory.CreateDirectory(outDir); File.WriteAllText(Path.Combine(outDir, "r73_gallery_report.json"), ER3Json.Write(rep, true), new UTF8Encoding(false)); }
            catch (Exception ex) { Debug.LogError("[R73Gallery] report write failed: " + ex.Message); }
            yield return WaitReal(0.3f);
        }
    }
}
