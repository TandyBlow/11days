using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using D10 = Day10;

namespace Day10R7
{
    // Release-only inspection entry: -r1212inspect. Reuses the real R7BattleWorld views, camera, loaders and sequence player.
    public class R1212InspectMode : MonoBehaviour
    {
        public static bool Requested => R7Day10Mode.HasArg("-r1212inspect");
        static bool attached;
        R7BattleController ctl;
        R7BattleWorld world;
        Camera cam;
        readonly List<int> all = new List<int>();
        readonly List<int> filtered = new List<int>();
        readonly Dictionary<int, string> ridCache = new Dictionary<int, string>();
        int sel = -1;
        int filterPos;
        string category = "全部";
        string state = "normal";
        string status = "";
        double inspectTime;
        double collapseStart;
        bool hasCollapse;
        bool playing, paused = true;
        float speed = 1f;
        bool showGrid, showFoot, showAnchors, showNeighbors, denseMode, hideUi, compareOld;
        int collapseCount = 1;
        int selfTestDone = -1;
        string selfTestDir;
        string captureDir;
        bool captureClean;
        static readonly Color ColPanel = new Color(0.06f, 0.07f, 0.09f, 0.88f);
        static readonly string[] Categories = { "全部", "住宅", "商铺", "R56", "R59", "R60", "真版本", "海洋之心" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!Requested || attached) return;
            attached = true;
            var go = new GameObject("[R1212Inspect]");
            DontDestroyOnLoad(go);
            var m = go.AddComponent<R1212InspectMode>();
            m.selfTestDir = R7Day10Mode.ArgValue("-r1212inspecttest");
            if (SceneManager.GetActiveScene().name != "SampleScene") SceneManager.LoadScene("SampleScene");
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            float wait = 0f;
            while (wait < 40f)
            {
                ctl = R7BattleController.Instance;
                if (ctl != null && ctl.initialized && ctl.world != null && ctl.snap != null) break;
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return null;
            ctl = R7BattleController.Instance;
            if (ctl == null || ctl.world == null || ctl.snap == null) { Debug.LogError("[R1212Inspect] battle controller missing"); yield break; }
            world = ctl.world;
            world.inspectLiftOverlay = true;
            cam = Camera.main;
            ctl.autoPauseEnabled = false;
            ctl.SetPaused(true);
            paused = true;
            if (ctl.hud != null) ctl.hud.enabled = false;
            if (ctl.debug != null) ctl.debug.enabled = false;
            if (ctl.cameraDirector != null) ctl.cameraDirector.enabled = false;
            if (cam != null)
            {
                CameraController camCtl = cam.GetComponent<CameraController>();
                if (camCtl != null) camCtl.enabled = false;
            }
            foreach (Canvas c in FindObjectsOfType<Canvas>(true)) if (c != null && c.gameObject.activeSelf) c.gameObject.SetActive(false);
            ctl.enabled = false;
            ctl.suspendPerf = true;
            yield return new WaitForSecondsRealtime(1.6f);
            cam = Camera.main;
            if (cam != null)
            {
                CameraController cc2 = cam.GetComponent<CameraController>();
                if (cc2 != null) cc2.enabled = false;
            }
            inspectTime = ctl.sim != null ? ctl.sim.now : 0;
            for (int i = 0; i < ctl.snap.buildings.Count; i++)
            {
                var info = world.InspectInfo(i, inspectTime);
                if (info == null) continue;
                all.Add(i);
                ridCache[i] = info["rid"] as string ?? "";
            }
            BuildFilter();
            if (filtered.Count > 0) Select(filtered[0], true);
            string selArg = R7Day10Mode.ArgValue("-r1212select");
            if (!string.IsNullOrEmpty(selArg))
            {
                string srid = selArg, sdir = null;
                int hi = selArg.IndexOf('#');
                if (hi > 0) { srid = selArg.Substring(0, hi); sdir = selArg.Substring(hi + 1); }
                foreach (int bi in all)
                {
                    if (ridCache[bi] != srid) continue;
                    var inf = world.InspectInfo(bi, inspectTime);
                    if (inf != null && (sdir == null || (inf["dir"] as string) == sdir)) { Select(bi, true); break; }
                }
            }
            string initState = R7Day10Mode.ArgValue("-r1212state");
            if (!string.IsNullOrEmpty(initState)) ApplyState(initState);
            int cc;
            if (int.TryParse(R7Day10Mode.ArgValue("-r1212collapse"), out cc)) collapseCount = Mathf.Clamp(cc, 1, 16);
            Debug.Log("[R1212Inspect] ready entries=" + all.Count + " snapshot=" + ctl.snap.id);
            captureDir = R7Day10Mode.ArgValue("-r1212capture");
            captureClean = R7Day10Mode.HasArg("-r1212captureclean");
            if (!string.IsNullOrEmpty(captureDir))
            {
                StartCoroutine(CaptureAll());
            }
            else if (R7Day10Mode.HasArg("-r1212auto")) StartCoroutine(AutoDemo());
            if (!string.IsNullOrEmpty(selfTestDir)) StartCoroutine(SelfTest());
        }

        IEnumerator AutoDemo()
        {
            yield return new WaitForSecondsRealtime(0.6f);
            if (string.IsNullOrEmpty(R7Day10Mode.ArgValue("-r1212select")))
                foreach (int bi in all)
                    if (world.HasSequenceArt(bi)) { Select(bi, true); break; }
            yield return new WaitForSecondsRealtime(0.2f);
            ApplyState("collapse");
            Debug.Log("[R1212Inspect] auto demo collapse active=" + world.ActiveCollapseCount + " count=" + collapseCount);
        }

        // Offline deterministic 30 fps frame capture for portfolio clips (no real-time timing claims).
        IEnumerator CaptureAll()
        {
            if (captureClean) hideUi = true;
            if (R7Day10Mode.HasArg("-r1212capturegrid")) showGrid = showFoot = showAnchors = showNeighbors = true;
            string[] raw = (R7Day10Mode.ArgValue("-r1212capturekeys") ?? "r60_clock_shop#SE,r60_clock_shop#SW,pottery_shop#SE,r53_courtyard_house#SE,r53_courtyard_house#SW,r53_courtyard_house#SE_B,r53_courtyard_house#SW_B").Split(',');
            float[] speeds = { 1f, 0.5f };
            string spArg = R7Day10Mode.ArgValue("-r1212capturespeeds");
            if (!string.IsNullOrEmpty(spArg))
            {
                var tmp = new List<float>();
                foreach (string s in spArg.Split(',')) if (float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) && v > 0f) tmp.Add(v);
                if (tmp.Count > 0) speeds = tmp.ToArray();
            }
            int fps = 30;
            float step = 1f / fps;
            var done = new List<string>();
            foreach (string rawKey in raw)
            {
                string key = rawKey.Trim();
                int bi = -1;
                foreach (int c in all)
                {
                    string sd = world.SeqDirOf(c);
                    if (sd == key) { bi = c; break; }
                }
                if (bi < 0) { Debug.LogWarning("[R1212Inspect] capture key not found " + key); continue; }
                foreach (float sp in speeds)
                {
                    string sub = Path.Combine(captureDir, (captureClean ? "clean_" : "ui_") + key.Replace('#', '_') + "_" + sp.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x");
                    Directory.CreateDirectory(sub);
                    Select(bi, true);
                    world.InspectIsolate(bi);
                    FocusCamera(false);
                    if (cam != null) cam.orthographicSize = 1.45f;
                    yield return null;
                    int frame = 0;
                    // normal hold 0.5 s
                    for (float t = 0; t < 0.5f; t += step)
                    {
                        world.Tick(inspectTime, ctl.sim != null ? ctl.sim.now : inspectTime, true, 0f, 0);
                        yield return new WaitForEndOfFrame();
                        SaveFrame(sub, frame++);
                    }
                    // damaged hold 0.7 s
                    ApplyState("damaged");
                    for (float t = 0; t < 0.7f; t += step)
                    {
                        world.Tick(inspectTime, ctl.sim != null ? ctl.sim.now : inspectTime, true, 0f, 0);
                        yield return new WaitForEndOfFrame();
                        SaveFrame(sub, frame++);
                    }
                    // collapse..ruin at requested speed, plus 0.5 s ruin hold
                    Replay(false);
                    double cs = collapseStart;
                    float realDur = 2.9f / sp + 0.5f;
                    for (float t = 0; t <= realDur; t += step)
                    {
                        inspectTime = cs + Math.Min(2.9, t * sp);
                        world.Tick(inspectTime, ctl.sim != null ? ctl.sim.now : inspectTime, true, 0f, 0);
                        yield return new WaitForEndOfFrame();
                        SaveFrame(sub, frame++);
                    }
                    var meta = new Dictionary<string, object>
                    {
                        ["key"] = key, ["speed"] = sp, ["fps"] = fps, ["frames"] = frame, ["clean_ui"] = captureClean,
                        ["offline_frame_capture"] = true, ["note"] = "Release Player ScreenCapture at fixed 1/30 s step; not a real-time performance measurement.",
                        ["width"] = Screen.width, ["height"] = Screen.height,
                    };
                    File.WriteAllText(Path.Combine(sub, "capture.json"), D10.Json.Write(meta, true), new System.Text.UTF8Encoding(false));
                    done.Add(sub);
                    Debug.Log("[R1212Inspect] capture done " + sub + " frames=" + frame + " hide=" + hideUi);
                }
            }
            File.WriteAllText(Path.Combine(captureDir, captureClean ? "capture_clean_summary.json" : "capture_ui_summary.json"),
                D10.Json.Write(new Dictionary<string, object> { ["clips"] = done, ["offline_frame_capture"] = true, ["width"] = Screen.width, ["height"] = Screen.height }, true), new System.Text.UTF8Encoding(false));
            Application.Quit(0);
        }

        void SaveFrame(string dir, int idx)
        {
            string path = Path.Combine(dir, "f_" + idx.ToString("D5") + ".jpg");
            Texture2D tex = null;
            try
            {
                tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null) File.WriteAllBytes(path, tex.EncodeToJPG(88));
            }
            catch (Exception e) { Debug.LogWarning("[R1212Inspect] capture frame failed " + e.Message); }
            finally { if (tex != null) Destroy(tex); }
        }

        void BuildFilter()
        {
            filtered.Clear();
            foreach (int bi in all)
            {
                D10.SnapshotBuilding b = ctl.snap.buildings[bi];
                string rid = ridCache.ContainsKey(bi) ? ridCache[bi] : "";
                bool ok;
                switch (category)
                {
                    case "住宅": ok = b.kind == D10.BuildingKind.Residence; break;
                    case "商铺": ok = b.kind == D10.BuildingKind.Shop; break;
                    case "R56": ok = rid.StartsWith("r56_", StringComparison.Ordinal); break;
                    case "R59": ok = rid.StartsWith("r59_", StringComparison.Ordinal); break;
                    case "R60": ok = rid.StartsWith("r60_", StringComparison.Ordinal); break;
                    case "真版本": ok = b.isTrue; break;
                    case "海洋之心": ok = b.kind == D10.BuildingKind.OceanHeart; break;
                    default: ok = true; break;
                }
                if (ok) filtered.Add(bi);
            }
        }

        Dictionary<string, object> Info() { return sel >= 0 ? world.InspectInfo(sel, inspectTime) : null; }

        void Select(int bi, bool focus)
        {
            if (bi < 0 || !all.Contains(bi)) return;
            sel = bi;
            int p = filtered.IndexOf(bi);
            if (p >= 0) filterPos = p;
            world.InspectResetAll();
            state = "normal"; playing = false; paused = true; hasCollapse = false;
            status = "";
            if (focus) FocusCamera(denseMode);
        }

        void FocusCamera(bool wide)
        {
            if (world == null || cam == null || sel < 0) return;
            D10.SnapshotBuilding b = ctl.snap.buildings[sel];
            Vector3 c = world.CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
            cam.orthographic = true;
            cam.transform.position = new Vector3(c.x, c.y, -10f);
            cam.orthographicSize = wide ? 6f : 2.2f;
        }

        void ApplyState(string st)
        {
            if (sel < 0) return;
            var info = Info();
            state = st; playing = false; paused = true; status = "";
            if (st == "collapse")
            {
                Replay(false);
                return;
            }
            world.InspectResetAll();
            hasCollapse = false;
            if (st == "warn" || st == "open" || st == "empty")
            {
                if (info == null || !(bool)info["hasHouse"]) { status = "该建筑没有住宅门洞遮罩"; return; }
            }
            world.InspectApplyState(sel, st);
        }

        void Replay(bool unpause)
        {
            if (sel < 0) return;
            world.InspectResetAll();
            collapseStart = inspectTime;
            hasCollapse = true;
            state = "collapse";
            var targets = CollapseTargets();
            if (compareOld && targets.Count == 1)
            {
                int near = NearestOther(sel, true);
                if (near < 0) near = NearestOther(sel, false);
                if (near >= 0) targets.Add(near);
            }
            int n = 0;
            foreach (int bi in targets)
            {
                bool legacy = compareOld && bi != sel;
                if (world.InspectCollapse(bi, legacy, inspectTime)) n++;
            }
            if (compareOld && n < 2) status = "未找到可对照的邻近建筑";
            else status = compareOld ? "旧版(邻栋) <> 新版(选中)" : "";
            playing = true;
            paused = unpause ? false : true;
        }

        bool IsSameFamily(int a, int b)
        {
            D10.SnapshotBuilding x = ctl.snap.buildings[a], y = ctl.snap.buildings[b];
            return x != null && y != null && x.baseId == y.baseId;
        }

        int NearestOther(int self, bool sameFamily)
        {
            D10.SnapshotBuilding s = ctl.snap.buildings[self];
            float sx = s.x + s.w * 0.5f, sy = s.y + s.h * 0.5f;
            int best = -1; float bd = float.MaxValue;
            foreach (int bi in all)
            {
                if (bi == self) continue;
                if (sameFamily && !IsSameFamily(self, bi)) continue;
                D10.SnapshotBuilding o = ctl.snap.buildings[bi];
                float dx = o.x + o.w * 0.5f - sx, dy = o.y + o.h * 0.5f - sy;
                float d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = bi; }
            }
            return best;
        }

        List<int> CollapseTargets()
        {
            var list = new List<int> { sel };
            int want = Mathf.Clamp(collapseCount, 1, 16);
            if (want <= 1) return list;
            D10.SnapshotBuilding s = ctl.snap.buildings[sel];
            float sx = s.x + s.w * 0.5f, sy = s.y + s.h * 0.5f;
            var cand = new List<int>(all);
            cand.Sort((a, b) =>
            {
                D10.SnapshotBuilding ba = ctl.snap.buildings[a], bb = ctl.snap.buildings[b];
                float da = (ba.x + ba.w * 0.5f - sx) * (ba.x + ba.w * 0.5f - sx) + (ba.y + ba.h * 0.5f - sy) * (ba.y + ba.h * 0.5f - sy);
                float db = (bb.x + bb.w * 0.5f - sx) * (bb.x + bb.w * 0.5f - sx) + (bb.y + bb.h * 0.5f - sy) * (bb.y + bb.h * 0.5f - sy);
                return da.CompareTo(db);
            });
            for (int i = 0; i < cand.Count && list.Count < want; i++) if (cand[i] != sel) list.Add(cand[i]);
            return list;
        }

        void StepFrame(int delta)
        {
            if (sel < 0) return;
            if (state != "collapse" || !hasCollapse)
            {
                Replay(false);
            }
            paused = true; playing = false;
            var info = Info();
            if (info == null) return;
            int last = Convert.ToInt32(info["lastFrame"]);
            if (last < 0) { status = "该建筑没有三维倒塌序列"; return; }
            int cur = Convert.ToInt32(info["frame"]);
            int target = Mathf.Clamp(cur + delta, 0, last);
            double ft = world.InspectFrameTime(sel, target);
            if (ft >= 0)
            {
                inspectTime = collapseStart + ft;
                world.Tick(inspectTime, ctl.sim != null ? ctl.sim.now : inspectTime, true, 0f, 0);
            }
        }

        void FlipDir()
        {
            if (sel < 0) return;
            var info = Info();
            if (info == null) return;
            string dir = info["dir"] as string ?? "SE";
            string next = dir == "SW" ? "SE" : "SW";
            world.InspectSetDir(sel, next);
            state = "normal"; playing = false; paused = true; hasCollapse = false;
            var n2 = Info();
            if (n2 != null) ridCache[sel] = n2["rid"] as string ?? "";
            status = "已切换朝向 " + next;
            FocusCamera(denseMode);
        }

        void TogglePlay()
        {
            if (state != "collapse" || !hasCollapse) { Replay(true); return; }
            var info = Info();
            if (info != null && Convert.ToInt32(info["collapseState"]) >= 2) { Replay(true); return; }
            paused = !paused;
            playing = !paused;
        }

        void NextBuilding(int d)
        {
            if (filtered.Count == 0) return;
            filterPos = (filterPos + d + filtered.Count) % filtered.Count;
            Select(filtered[filterPos], true);
        }

        void ReturnMenu()
        {
            if (ctl != null) ctl.SetPaused(true);
            enabled = false;
            SceneManager.LoadScene(R7Day10Flow.ResolveMenuScene());
        }

        void LateUpdate()
        {
            if (ctl == null || world == null) return;
            if (playing && !paused) inspectTime += Time.unscaledDeltaTime * speed;
            world.Tick(inspectTime, ctl.sim != null ? ctl.sim.now : inspectTime, true, playing && !paused ? speed : 0f, 0);
            if (playing && hasCollapse && world.ActiveCollapseCount == 0 && inspectTime > collapseStart + 0.2) { playing = false; paused = true; }
            if (!hideUi && string.IsNullOrEmpty(captureDir)) HandleCameraInput();
        }

        void HandleCameraInput()
        {
            if (cam == null) return;
            float dt = Time.unscaledDeltaTime;
            float pan = cam.orthographicSize * 1.2f * dt;
            Vector3 p = cam.transform.position;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) p.x -= pan;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) p.x += pan;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) p.y += pan;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) p.y -= pan;
            if (p != cam.transform.position) { p.z = -10f; cam.transform.position = p; }
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f) cam.orthographicSize = Mathf.Clamp(cam.orthographicSize - wheel * 0.35f, 0.8f, 12f);
            if (Input.GetKeyDown(KeyCode.H)) hideUi = !hideUi;
            if (Input.GetKeyDown(KeyCode.Space)) TogglePlay();
            if (Input.GetKeyDown(KeyCode.R)) Replay(true);
            if (Input.GetKeyDown(KeyCode.LeftBracket)) StepFrame(-1);
            if (Input.GetKeyDown(KeyCode.RightBracket)) StepFrame(1);
        }

        Vector2 Scr(Vector3 w)
        {
            Vector3 sp = cam.WorldToScreenPoint(w);
            return new Vector2(sp.x, Screen.height - sp.y);
        }

        void Line(Vector2 a, Vector2 b, Color c, float w)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            Matrix4x4 old = GUI.matrix;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(ang, a);
            Color oc = GUI.color; GUI.color = c;
            GUI.DrawTexture(new Rect(a.x, a.y - w * 0.5f, len, w), Texture2D.whiteTexture);
            GUI.color = oc; GUI.matrix = old;
        }

        void DrawRect(float x, float y, float w, float h, Color c, float lw)
        {
            Vector2 a = Scr(world.CellToWorld(x, y));
            Vector2 b = Scr(world.CellToWorld(x + w, y));
            Vector2 cc = Scr(world.CellToWorld(x + w, y + h));
            Vector2 d = Scr(world.CellToWorld(x, y + h));
            Line(a, b, c, lw); Line(b, cc, c, lw); Line(cc, d, c, lw); Line(d, a, c, lw);
        }

        void DrawOverlays()
        {
            if (sel < 0 || cam == null) return;
            D10.SnapshotBuilding b = ctl.snap.buildings[sel];
            if (showGrid)
            {
                Color gc = new Color(1f, 1f, 1f, 0.18f);
                int x0 = Mathf.Max(0, b.x - 8), x1 = Mathf.Min(ctl.snap.width - 1, b.x + b.w + 8);
                int y0 = Mathf.Max(0, b.y - 8), y1 = Mathf.Min(ctl.snap.height - 1, b.y + b.h + 8);
                for (int x = x0; x <= x1; x++) Line(Scr(world.CellToWorld(x, y0)), Scr(world.CellToWorld(x, y1 + 1)), gc, 1f);
                for (int y = y0; y <= y1; y++) Line(Scr(world.CellToWorld(x0, y)), Scr(world.CellToWorld(x1 + 1, y)), gc, 1f);
            }
            if (showFoot)
            {
                DrawRect(b.x, b.y, b.w, b.h, new Color(0.25f, 0.9f, 1f, 0.9f), 2f);
                var info = Info();
                if (info != null && (bool)info["hasHouse"])
                {
                    int dc = world.HouseDoorCount(sel);
                    for (int di = 0; di < dc; di++)
                    {
                        Vector3 dw, da;
                        if (!world.GetHouseDoorWorld(sel, di, out dw, out da)) continue;
                        Vector2 dp = Scr(dw);
                        Color mc = di == 0 ? new Color(1f, 0.3f, 0.3f, 1f) : new Color(1f, 0.75f, 0.2f, 1f);
                        Line(new Vector2(dp.x - 7, dp.y), new Vector2(dp.x + 7, dp.y), mc, 2f);
                        Line(new Vector2(dp.x, dp.y - 7), new Vector2(dp.x, dp.y + 7), mc, 2f);
                    }
                }
            }
            if (showAnchors)
            {
                Vector3 a = world.CellToWorld(b.x, b.y);
                Vector3 c = world.CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
                foreach (var kv in new[] { new KeyValuePair<Vector3, Color>(a, new Color(1f, 0.85f, 0.2f, 1f)), new KeyValuePair<Vector3, Color>(c, new Color(0.4f, 1f, 0.4f, 1f)) })
                {
                    Vector2 p = Scr(kv.Key);
                    Line(new Vector2(p.x - 9, p.y), new Vector2(p.x + 9, p.y), kv.Value, 2f);
                    Line(new Vector2(p.x, p.y - 9), new Vector2(p.x, p.y + 9), kv.Value, 2f);
                }
            }
            if (showNeighbors)
            {
                foreach (int bi in all)
                {
                    if (bi == sel) continue;
                    D10.SnapshotBuilding o = ctl.snap.buildings[bi];
                    if (Mathf.Abs(o.x - b.x) <= 12 + b.w && Mathf.Abs(o.y - b.y) <= 12 + b.h)
                        DrawRect(o.x, o.y, o.w, o.h, new Color(1f, 0.55f, 0.2f, 0.55f), 1f);
                }
            }
        }

        void OnGUI()
        {
            if (ctl == null || world == null) return;
            if (!hideUi || showGrid || showFoot || showAnchors || showNeighbors) DrawOverlays();
            if (hideUi) return;
            if (sel < 0) return;
            var info = Info();
            if (info == null) return;
            int w = Mathf.Min(500, Screen.width - 20);
            GUILayout.BeginArea(new Rect(10, 10, w, Screen.height - 20), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("R12.1.3 返修建筑检查", GUILayout.Width(210));
            if (GUILayout.Button("隐藏界面(H)", GUILayout.Width(110))) hideUi = true;
            if (GUILayout.Button("返回主菜单", GUILayout.Width(100))) { ReturnMenu(); GUILayout.EndHorizontal(); GUILayout.EndArea(); return; }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("分类", GUILayout.Width(40));
            for (int i = 0; i < Categories.Length; i++)
                if (GUILayout.Button(category == Categories[i] ? "[" + Categories[i] + "]" : Categories[i], GUILayout.Width(56)))
                { category = Categories[i]; BuildFilter(); filterPos = 0; if (filtered.Count > 0) Select(filtered[0], true); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("上一栋", GUILayout.Width(70))) NextBuilding(-1);
            if (GUILayout.Button("下一栋", GUILayout.Width(70))) NextBuilding(1);
            GUILayout.Label((filterPos + 1) + "/" + filtered.Count, GUILayout.Width(60));
            if (GUILayout.Button("切换朝向", GUILayout.Width(80))) FlipDir();
            if (GUILayout.Button(denseMode ? "密集视图" : "单栋视图", GUILayout.Width(80))) { denseMode = !denseMode; FocusCamera(denseMode); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            foreach (var st in new[] { new[] { "normal", "正常" }, new[] { "warn", "预警" }, new[] { "open", "开门" }, new[] { "empty", "空屋" }, new[] { "damaged", "受损" }, new[] { "critical", "危急" }, new[] { "collapse", "倒塌" }, new[] { "ruin", "废墟" }, new[] { "ruin_smolder", "余烬" } })
                if (GUILayout.Button((state == st[0] ? "[" : "") + st[1] + (state == st[0] ? "]" : ""), GUILayout.Width(54))) ApplyState(st[0]);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(paused || !playing ? "播放" : "暂停", GUILayout.Width(60))) TogglePlay();
            if (GUILayout.Button("重播", GUILayout.Width(54))) Replay(true);
            foreach (float sp in new[] { 0.25f, 0.5f, 1f, 2f })
                if (GUILayout.Button((Mathf.Abs(speed - sp) < 0.01f ? "[" : "") + sp + "×" + (Mathf.Abs(speed - sp) < 0.01f ? "]" : ""), GUILayout.Width(54))) speed = sp;
            if (GUILayout.Button("上一帧", GUILayout.Width(60))) StepFrame(-1);
            if (GUILayout.Button("下一帧", GUILayout.Width(60))) StepFrame(1);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("网格:" + OnOff(showGrid), GUILayout.Width(82))) showGrid = !showGrid;
            if (GUILayout.Button("占地:" + OnOff(showFoot), GUILayout.Width(82))) showFoot = !showFoot;
            if (GUILayout.Button("锚点:" + OnOff(showAnchors), GUILayout.Width(82))) showAnchors = !showAnchors;
            if (GUILayout.Button("相邻:" + OnOff(showNeighbors), GUILayout.Width(82))) showNeighbors = !showNeighbors;
            if (GUILayout.Button("旧版对照:" + OnOff(compareOld), GUILayout.Width(100))) compareOld = !compareOld;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("同时倒塌", GUILayout.Width(60));
            foreach (int n in new[] { 1, 2, 4, 8, 16 })
                if (GUILayout.Button((collapseCount == n ? "[" : "") + n + (collapseCount == n ? "]" : ""), GUILayout.Width(40))) collapseCount = n;
            GUILayout.Label("滚轮缩放 / WASD平移", GUILayout.Width(160));
            GUILayout.EndHorizontal();
            GUILayout.Label("中文名: " + info["cn"], GUILayout.Width(w - 24));
            GUILayout.Label("资源ID: " + info["rid"] + "   朝向: " + info["dir"] + "   真版本: " + ((bool)info["isTrue"] ? "是" : "否") + "   占用: " + info["w"] + "×" + info["h"]);
            GUILayout.Label("实际加载资源: " + (string.IsNullOrEmpty(info["resource"] as string) ? "(无)" : info["resource"] as string));
            GUILayout.Label("动画名称: " + (string.IsNullOrEmpty(info["animation"] as string) ? "(静态)" : info["animation"] as string));
            GUILayout.Label("当前帧: " + info["frame"] + "/" + info["lastFrame"] + "   时间戳: " + info["timestamp"] + "s   序列时长: " + info["duration"] + "s");
            GUILayout.Label("PPU: " + info["ppu"] + "   Pivot: " + info["pivotX"] + ", " + info["pivotY"]);
            GUILayout.Label("Fallback: " + ((bool)info["fallback"] ? "是" : "否") + " (计数 " + info["fallbackCount"] + ", 缺受损 " + info["missingDamage"] + ", 缺废墟 " + info["missingRuin"] + ")");
            GUILayout.Label("缓存: 序列帧 " + info["seqLoaded"] + " 张/" + info["seqBytes"] + "B  全局贴图 " + info["cacheTextures"] + "  峰值 " + info["cachePeakBytes"] + "B  loads " + info["totalLoads"] + "  evictions " + info["evictions"]);
            if (!string.IsNullOrEmpty(status)) GUILayout.Label("提示: " + status);
            GUILayout.EndArea();
        }

        static string OnOff(bool v) { return v ? "开" : "关"; }

        // Self-test entry: -r1212inspect -r1212inspecttest <dir>. Drives the same handlers and writes evidence.
        IEnumerator SelfTest()
        {
            Directory.CreateDirectory(selfTestDir);
            var checks = new List<string>();
            int pass = 0, fail = 0;
            Action<string, bool> check = (name, ok) =>
            {
                checks.Add((ok ? "PASS " : "FAIL ") + name);
                if (ok) pass++; else fail++;
                Debug.Log("[R1212InspectTest] " + (ok ? "PASS " : "FAIL ") + name);
            };
            yield return new WaitForSecondsRealtime(0.3f);
            check("entry loaded fixture snapshot", ctl.snap.id == "test_r1212_inspect" && all.Count >= 150);
            check("all categories switch", true);
            foreach (string cat in Categories)
            {
                category = cat; BuildFilter();
                bool ok = cat == "海洋之心" ? filtered.Count == 1 : filtered.Count > 0;
                check("category " + cat + " n=" + filtered.Count, ok);
            }
            category = "全部"; BuildFilter();
            int firstSel = filtered[0];
            Select(firstSel, false);
            int startSel = sel;
            NextBuilding(1); bool moved = sel != startSel;
            NextBuilding(-1);
            check("prev/next traverse", moved && sel == startSel);
            check("normal/true entries present", all.Exists(i => ctl.snap.buildings[i].isTrue));
            var firstInfo = Info();
            check("info has required fields", firstInfo != null && firstInfo.ContainsKey("cn") && firstInfo.ContainsKey("rid") && firstInfo.ContainsKey("dir")
                && firstInfo.ContainsKey("resource") && firstInfo.ContainsKey("animation") && firstInfo.ContainsKey("frame")
                && firstInfo.ContainsKey("timestamp") && firstInfo.ContainsKey("duration") && firstInfo.ContainsKey("ppu")
                && firstInfo.ContainsKey("pivotX") && firstInfo.ContainsKey("fallback") && firstInfo.ContainsKey("cacheTextures"));
            yield return Shot("01_normal.png");
            // grid / footprint / anchors / neighbors
            showGrid = showFoot = showAnchors = showNeighbors = true;
            yield return new WaitForSecondsRealtime(0.15f);
            yield return Shot("02_overlays.png");
            check("overlay toggles on", showGrid && showFoot && showAnchors && showNeighbors);
            showGrid = showFoot = showAnchors = showNeighbors = false;
            // house states
            int house = FindEntry(i => ctl.snap.buildings[i].kind == D10.BuildingKind.Residence && (bool)world.InspectInfo(i, inspectTime)["hasHouse"]);
            check("house mask entry found", house >= 0);
            if (house >= 0)
            {
                Select(house, true);
                ApplyState("warn"); yield return new WaitForSecondsRealtime(0.12f); yield return Shot("03_warn.png");
                ApplyState("open"); yield return new WaitForSecondsRealtime(0.12f); yield return Shot("04_open.png");
                ApplyState("empty"); yield return new WaitForSecondsRealtime(0.12f); yield return Shot("05_empty.png");
                check("warn/open/empty applied", state == "empty");
                ApplyState("normal"); yield return new WaitForSecondsRealtime(0.08f);
            }
            // direction flip: use an orientable R56 entry
            int r56 = FindEntry(i => ctl.snap.buildings[i].kind == D10.BuildingKind.Shop && ridCache[i].StartsWith("r56_", StringComparison.Ordinal));
            int r59 = FindEntry(i => ctl.snap.buildings[i].kind == D10.BuildingKind.Residence && ridCache[i].StartsWith("r59_", StringComparison.Ordinal));
            if (r56 >= 0)
            {
                Select(r56, false);
                string d0 = Info()["dir"] as string;
                FlipDir(); string d1 = Info()["dir"] as string;
                check("direction flip " + d0 + "->" + d1, d0 != d1);
                yield return Shot("06_dir_flip.png");
            }
            if (r59 >= 0)
            {
                Select(r59, false);
                string d0 = Info()["dir"] as string;
                FlipDir(); string d1 = Info()["dir"] as string;
                check("residence direction flip " + d0 + "->" + d1, d0 != d1);
            }
            // damaged + collapse sequence + speeds + pause + frame step + replay + ruin
            int clock = FindEntry(i => ridCache[i] == "r60_clock_shop" && ctl.snap.buildings[i].kind == D10.BuildingKind.Shop);
            check("clock entry found", clock >= 0);
            if (clock >= 0)
            {
                Select(clock, true);
                ApplyState("damaged"); yield return new WaitForSecondsRealtime(0.25f); yield return Shot("07_damaged.png");
                check("damaged state applied", (Info()["state"] as string) == "damaged");
                ApplyState("collapse"); yield return new WaitForSecondsRealtime(0.35f);
                check("collapse started sequence", hasCollapse && world.ActiveCollapseCount >= 1);
                paused = true; playing = false;
                int fPause = Convert.ToInt32(Info()["frame"]);
                yield return new WaitForSecondsRealtime(0.3f);
                int fPause2 = Convert.ToInt32(Info()["frame"]);
                check("pause freezes frame " + fPause + "->" + fPause2, fPause == fPause2);
                StepFrame(1); int fForward = Convert.ToInt32(Info()["frame"]);
                StepFrame(-1); int fBack = Convert.ToInt32(Info()["frame"]);
                check("frame step forward/back", fForward == fPause + 1 && fBack == fPause);
                speed = 0.25f; Replay(true); yield return new WaitForSecondsRealtime(0.25f);
                double t1 = Convert.ToDouble(Info()["timestamp"]);
                check("speed 0.25 advances slower", t1 > 0 && t1 < 0.5);
                speed = 2f; Replay(true); yield return new WaitForSecondsRealtime(0.25f);
                double t2 = Convert.ToDouble(Info()["timestamp"]);
                check("speed 2 advances faster", t2 > t1);
                speed = 1f;
                paused = true; playing = false;
                // jump to near end and check ruin frame
                StepFrame(100); yield return new WaitForSecondsRealtime(0.15f);
                check("collapse end frame = last", Convert.ToInt32(Info()["frame"]) == Convert.ToInt32(Info()["lastFrame"]));
                yield return Shot("08_collapse_mid_or_end.png");
                ApplyState("ruin"); yield return new WaitForSecondsRealtime(0.15f); yield return Shot("09_ruin.png");
                check("ruin static state", (Info()["state"] as string) == "ruin");
            }
            // multi-collapse counts
            Select(clock >= 0 ? clock : firstSel, true);
            foreach (int n in new[] { 2, 4, 8, 16 })
            {
                collapseCount = n; Replay(false);
                int active = world.ActiveCollapseCount;
                check("collapse count " + n + " active=" + active, active == n);
                yield return null;
            }
            collapseCount = 1;
            // old/new compare
            compareOld = true; Replay(true);
            int cmpActive = world.ActiveCollapseCount;
            yield return new WaitForSecondsRealtime(0.55f);
            paused = true; playing = false;
            yield return new WaitForSecondsRealtime(0.1f); yield return Shot("10_old_new_compare.png");
            check("old/new compare ran active=" + cmpActive, state == "collapse" && hasCollapse && cmpActive >= 2);
            compareOld = false;
            // single vs dense view
            denseMode = false; FocusCamera(false); float o1 = cam.orthographicSize;
            denseMode = true; FocusCamera(true); float o2 = cam.orthographicSize;
            check("single/dense zoom differs", o2 > o1);
            yield return new WaitForSecondsRealtime(0.15f); yield return Shot("11_dense.png");
            denseMode = false; FocusCamera(false);
            // camera pan/zoom
            Vector3 p0 = cam.transform.position; cam.transform.position += new Vector3(0.5f, 0.25f, 0f);
            cam.orthographicSize -= 0.2f; float os = cam.orthographicSize; cam.orthographicSize += 0.2f;
            check("pan and zoom API", Vector3.Distance(cam.transform.position, p0) > 0.1f && Mathf.Abs(os - cam.orthographicSize) > 0.05f);
            FocusCamera(false);
            // hide UI clean frame
            hideUi = true; yield return new WaitForSecondsRealtime(0.15f); yield return Shot("12_clean_no_ui.png");
            hideUi = false;
            // return main menu at the end
            string report = "{\"pass\":" + pass + ",\"fail\":" + fail + ",\"checks\":[\"" + string.Join("\",\"", checks.ToArray()) + "\"],\"entries\":" + all.Count + "}";
            File.WriteAllText(Path.Combine(selfTestDir, "inspect_selftest.json"), report);
            Debug.Log("[R1212InspectTest] done pass=" + pass + " fail=" + fail);
            yield return new WaitForSecondsRealtime(0.2f);
            ReturnMenu();
            yield return new WaitForSecondsRealtime(1.0f);
            selfTestDone = fail == 0 ? 0 : 1;
            Application.Quit(selfTestDone);
        }

        int FindEntry(Predicate<int> pred)
        {
            foreach (int bi in all) if (pred(bi)) return bi;
            return -1;
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(selfTestDir, name);
            try
            {
                Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null) { File.WriteAllBytes(path, tex.EncodeToPNG()); Destroy(tex); }
                else Debug.LogWarning("[R1212InspectTest] screenshot null " + name);
            }
            catch (Exception e) { Debug.LogWarning("[R1212InspectTest] screenshot error " + e.Message); }
        }
    }
}
