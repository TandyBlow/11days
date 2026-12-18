using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // R7.1 day-10 opening: real-time director for the cold transition, focus-house close-up,
    // resident exit + graying, camera pull-back and handover. The simulation only ever runs
    // at 1x / 0.30x / 0x through SimScale; no rules, ticks or events are added or skipped.
    public class R7OpeningDirector : MonoBehaviour
    {
        public bool Active { get; private set; }
        public float SimScale { get; private set; } = 1f;
        public string Phase { get; private set; } = "cool";
        public int FocusHouse => focus;

        R7BattleController ctrl;
        R7BattleWorld world;
        R7Hud hud;
        Camera cam;
        CameraController cc;
        Transform camT;
        float t0, tPhase, openAt, pullAt, pushAt;
        int focus = -1;
        bool warnStarted, waitPush, pullStarted, finished, hbStarted, skipShown;
        readonly List<int> waveHouses = new List<int>();
        bool camAnim;
        Vector3 camFromPos, camToPos;
        float camFromSize, camToSize, camT0, camDur, camEndAt;
        class TreeFade { public SpriteRenderer sr; public MaterialPropertyBlock block; public float cur = 1f, target = 1f; }
        readonly List<TreeFade> treeFades = new List<TreeFade>();
        static readonly int ColorId = Shader.PropertyToID("_Color");
        float autoSkipAt = -1f;
        bool shots;
        string shotDir;
        float[] shotTimes;
        int shotIdx;

        const float CoolDur = 2.2f;
        const float WarnHold = 2.0f;
        const float OpenSlow = 0.30f;
        const float PullDelay = 3.55f;
        const float PullDur = 2.0f;
        const float PullHold = 0.45f;

        public void Initialize(R7BattleController c)
        {
            ctrl = c; world = c.world; hud = c.hud;
            cam = Camera.main;
            cc = cam != null ? cam.GetComponent<CameraController>() : null;
            camT = cam != null ? cam.transform : null;
            t0 = Time.unscaledTime; tPhase = t0;
            Active = true; SimScale = 1f; Phase = "cool";
            string sk = R7Day10Mode.ArgValue("-r71skip");
            float sec;
            if (!string.IsNullOrEmpty(sk) && float.TryParse(sk, NumberStyles.Float, CultureInfo.InvariantCulture, out sec))
                autoSkipAt = Mathf.Max(0f, sec);
            shots = R7Day10Mode.HasArg("-r71shots");
            shotDir = R7Day10Mode.DebugOutDir;
            if (shots && string.IsNullOrEmpty(shotDir)) shotDir = Application.persistentDataPath;
            shotTimes = new[] { 0.7f, 1.6f, 2.6f, 3.4f, 4.3f, 4.9f, 5.6f, 6.1f, 7.0f, 7.8f, 8.6f, 9.3f, 10.0f, 10.8f, 11.4f, 12.0f, 12.6f };
            if (hud != null)
            {
                hud.OnSkipTriggered = Skip;
                hud.SetSkipVisible(false);
                hud.SetWidgetsAlphaTarget(0f);
                hud.SetFogTarget(0f);
            }
            Debug.Log("[R71] opening start snapshot=" + (ctrl.snap != null ? ctrl.snap.id : "?") + " autoSkip=" + autoSkipAt.ToString("0.##", CultureInfo.InvariantCulture));
        }

        public void HandleEvent(Dictionary<string, object> e)
        {
            if (!Active || finished) return;
            string type = D10.Json.Str(e, "type", "");
            if (type == "wave" && !warnStarted)
            {
                if (D10.Json.Int(e, "wave", 1) != 1) return;
                waveHouses.Clear();
                var hs = D10.Json.Arr(e.ContainsKey("houses") ? e["houses"] : null);
                if (hs != null) foreach (object o in hs) waveHouses.Add(Convert.ToInt32(o));
                StartWarn();
            }
        }

        public void Tick(float udt)
        {
            if (!Active || finished) return;
            float now = Time.unscaledTime;
            float el = now - t0;
            if (cc != null && cc.ManualInputWanted()
                && (Phase == "warn" || Phase == "open" || Phase == "pullback" || Phase == "fallback"))
            {
                FinishCommon(false, "manual");
                return;
            }
            if (autoSkipAt >= 0f && el >= autoSkipAt) { Skip(); return; }
            if (shots) TakeShots(el);

            float cold = Mathf.Clamp01(el / CoolDur);
            world.SetCold(cold);
            if (hud != null)
            {
                hud.SetWidgetsAlphaTarget(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1.9f, el)));
                hud.SetFogTarget(0.55f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 2.2f, el)));
            }
            if (!hbStarted && el >= 1.3f)
            {
                hbStarted = true;
                AudioManager.BeginHeartbeat();
                AudioManager.SetHeartbeatIntensity(0.25f);
            }
            if (!skipShown && el >= 0.6f && hud != null)
            {
                skipShown = true;
                hud.SetSkipVisible(true);
            }

            switch (Phase)
            {
                case "cool":
                    SimScale = 1f;
                    break;
                case "warn":
                    SimScale = 0f;
                    if (waitPush && now >= pushAt) { waitPush = false; StartFocusMove(); }
                    TickCam(now);
                    if (now - tPhase >= WarnHold)
                    {
                        if (focus >= 0) world.RequestHouseOpen(focus);
                        openAt = now; tPhase = now; Phase = "open";
                        SimScale = OpenSlow;
                        AudioManager.SetHeartbeatIntensity(0.45f);
                    }
                    break;
                case "open":
                    SimScale = OpenSlow;
                    TickCam(now);
                    if (!pullStarted && now - openAt >= PullDelay)
                    {
                        pullStarted = true; pullAt = now; tPhase = now; Phase = "pullback";
                        world.FlushHouseSchedules();
                        RestoreTrees();
                        StartPullback(PullDur);
                        AudioManager.SetHeartbeatIntensity(0.55f);
                    }
                    break;
                case "pullback":
                case "fallback":
                    SimScale = Phase == "pullback" ? Mathf.Lerp(OpenSlow, 1f, Mathf.Clamp01((now - pullAt) / PullDur)) : 1f;
                    TickCam(now);
                    if (!camAnim && now >= camEndAt + PullHold) FinishCommon(false, "auto");
                    break;
            }
        }

        void StartWarn()
        {
            warnStarted = true;
            tPhase = Time.unscaledTime;
            Phase = "warn";
            focus = PickFocus();
            if (focus < 0)
            {
                // 没有可特写的住宅：跳过特写，沿用平缓拉回全岛中景
                Phase = "fallback";
                SimScale = 1f;
                pullAt = Time.unscaledTime;
                if (hud != null) hud.SetSkipVisible(false);
                Vector3 pos; float size;
                TownView(out pos, out size);
                SetCamTarget(pos, size, 1.1f);
                return;
            }
            world.DeferHouseOpen(focus);
            world.RequestHouseWarn(focus, 0f);
            int k = 0;
            for (int i = 0; i < waveHouses.Count; i++)
            {
                int h = waveHouses[i];
                if (h == focus) continue;
                world.RequestHouseWarn(h, 0.8f + k * 0.45f);
                k++;
            }
            AudioManager.SetHeartbeatIntensity(0.45f);
            waitPush = true;
            pushAt = Time.unscaledTime + 0.05f;
            Debug.Log("[R71] wave1 focus house=" + focus + " waveHouses=" + waveHouses.Count);
        }

        void TownView(out Vector3 pos, out float size)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            D10.Snapshot snap = ctrl.snap;
            if (snap != null)
            {
                foreach (D10.SnapshotBuilding b in snap.buildings)
                {
                    Vector3[] pts =
                    {
                        world.CellToWorld(b.x, b.y), world.CellToWorld(b.x + b.w, b.y),
                        world.CellToWorld(b.x, b.y + b.h), world.CellToWorld(b.x + b.w, b.y + b.h)
                    };
                    foreach (Vector3 p in pts)
                    {
                        minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                        minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                    }
                }
            }
            if (minX > maxX) { pos = camT != null ? camT.position : Vector3.zero; size = 4f; return; }
            float aspect = cam != null ? Mathf.Max(0.1f, cam.aspect) : 1.78f;
            float ex = (maxX - minX) * 0.5f, ey = (maxY - minY) * 0.5f;
            pos = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, camT != null ? camT.position.z : -10f);
            size = Mathf.Clamp(Mathf.Max(ey, ex / aspect) * 1.15f, 3.2f, 6.8f);
        }

        int PickFocus()
        {
            string ov = R7Day10Mode.ArgValue("-r71focus");
            int forced;
            if (!string.IsNullOrEmpty(ov) && int.TryParse(ov, out forced) && world.CanPresentHouse(forced)) return forced;
            int best = -1; float bestScore = float.MaxValue;
            D10.Snapshot snap = ctrl.snap;
            for (int i = 0; i < waveHouses.Count; i++)
            {
                int h = waveHouses[i];
                if (!world.CanPresentHouse(h)) continue;
                D10.SnapshotBuilding b = snap.buildings[h];
                Vector3 a = world.CellToWorld(b.x, b.y);
                int occ = 0, near = 0;
                foreach (D10.SnapshotBuilding b2 in snap.buildings)
                {
                    if (b2 == b) continue;
                    bool big = b2.kind == D10.BuildingKind.Residence || b2.kind == D10.BuildingKind.Shop || b2.kind == D10.BuildingKind.OceanHeart;
                    if (!big) continue;
                    Vector3 p = world.CellToWorld(b2.x, b2.y);
                    float dx = p.x - a.x, dy = p.y - a.y;
                    if (Mathf.Abs(dx) < 1.5f && dy < -0.08f && dy > -1.9f) occ++;
                    if (dx * dx + dy * dy < 6.76f) near++;
                }
                float score = occ * 10f - near * 0.25f + (b.pop ?? 0) * 0.02f;
                if (score < bestScore) { bestScore = score; best = h; }
            }
            return best;
        }

        void StartFocusMove()
        {
            Vector3 door, anchor;
            if (!world.GetHouseDoorWorld(focus, out door, out anchor)) return;
            D10.SnapshotBuilding b = ctrl.snap.buildings[focus];
            Vector3 pos = anchor + new Vector3((door.x - anchor.x) * 0.25f + 0.06f, 0.44f + b.h * 0.025f, 0f);
            float size = Mathf.Clamp(0.95f + b.w * 0.03f, 1.0f, 1.35f);
            SetCamTarget(pos, size, 1.5f);
            FadeTreesNear(anchor, 2.2f);
        }

        void StartPullback(float dur)
        {
            Vector3 door, anchor;
            if (!world.GetHouseDoorWorld(focus, out door, out anchor))
            {
                anchor = camT != null ? camT.position : Vector3.zero;
                D10.SnapshotBuilding bb = focus >= 0 && focus < ctrl.snap.buildings.Count ? ctrl.snap.buildings[focus] : null;
                int w0 = bb != null ? bb.w : 4;
                SetCamTarget(anchor + new Vector3(0.10f, 0.55f, 0f), 2.0f + w0 * 0.07f, dur);
                return;
            }
            D10.SnapshotBuilding b = ctrl.snap.buildings[focus];
            Vector3 pos = anchor + new Vector3(0.10f, 0.55f + b.h * 0.05f, 0f);
            float size = Mathf.Clamp(2.0f + b.w * 0.07f, 2.1f, 2.6f);
            SetCamTarget(pos, size, dur);
        }

        void FadeTreesNear(Vector3 anchor, float radius)
        {
            R54TreeVisual[] trees = FindObjectsOfType<R54TreeVisual>();
            Vector3 center = anchor + new Vector3(0f, 0.8f, 0f);
            foreach (R54TreeVisual t in trees)
            {
                if (t == null) continue;
                Vector3 p = t.transform.position;
                if ((p - center).magnitude > radius) continue;
                if (p.y > anchor.y + 1.2f) continue;
                SpriteRenderer sr = t.GetComponent<SpriteRenderer>();
                if (sr == null) continue;
                var tf = new TreeFade { sr = sr, block = new MaterialPropertyBlock(), target = 0.22f };
                treeFades.Add(tf);
            }
        }

        void RestoreTrees()
        {
            for (int i = 0; i < treeFades.Count; i++) treeFades[i].target = 1f;
        }

        void Update()
        {
            if (treeFades.Count == 0) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = treeFades.Count - 1; i >= 0; i--)
            {
                TreeFade tf = treeFades[i];
                if (tf.sr == null) { treeFades.RemoveAt(i); continue; }
                if (!Mathf.Approximately(tf.cur, tf.target))
                {
                    float dur = tf.target < tf.cur ? 0.30f : 0.45f;
                    tf.cur = Mathf.MoveTowards(tf.cur, tf.target, dt / dur);
                    tf.sr.GetPropertyBlock(tf.block);
                    tf.block.SetColor(ColorId, new Color(1f, 1f, 1f, tf.cur));
                    tf.sr.SetPropertyBlock(tf.block);
                }
                else if (tf.target >= 0.999f) treeFades.RemoveAt(i);
            }
        }

        void SetCamTarget(Vector3 pos, float size, float dur)
        {
            if (camT == null || cam == null) return;
            camFromPos = camT.position;
            camFromSize = cam.orthographicSize;
            camToPos = new Vector3(pos.x, pos.y, camFromPos.z);
            camToSize = size;
            camT0 = Time.unscaledTime;
            camDur = Mathf.Max(0.01f, dur);
            camEndAt = camT0 + camDur;
            camAnim = true;
            if (cc != null) cc.SetCinematic(true);
        }

        void TickCam(float now)
        {
            if (!camAnim || camT == null) return;
            float k = Mathf.Clamp01((now - camT0) / camDur);
            float e = k * k * (3f - 2f * k);
            camT.position = Vector3.Lerp(camFromPos, camToPos, e);
            cam.orthographicSize = Mathf.Lerp(camFromSize, camToSize, e);
            if (k >= 1f) camAnim = false;
        }

        void TakeShots(float el)
        {
            while (shotIdx < shotTimes.Length && el >= shotTimes[shotIdx])
            {
                try
                {
                    Directory.CreateDirectory(shotDir);
                    ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "open_t" + shotTimes[shotIdx].ToString("00.0", CultureInfo.InvariantCulture) + ".png"));
                }
                catch (Exception ex) { Debug.LogWarning("[R71] shot failed: " + ex.Message); }
                shotIdx++;
            }
        }

        public void Skip()
        {
            if (!Active || finished) return;
            FinishCommon(true, "skip");
        }

        public void ForceEnd()
        {
            if (!Active || finished) return;
            FinishCommon(false, "force");
        }

        void FinishCommon(bool skipped, string why)
        {
            if (finished) return;
            finished = true;
            camAnim = false;
            if (cc != null) cc.SetCinematic(false);
            RestoreTrees();
            world.SetCold(1f);
            world.FlushHouseSchedules();
            if (hud != null)
            {
                hud.SetWidgetsAlphaTarget(1f);
                hud.SetFogTarget(0.35f);
                hud.EndOpening();
            }
            AudioManager.BeginR71BattleMusic();
            AudioManager.SetHeartbeatIntensity(0.35f);
            SimScale = 1f;
            Active = false;
            Phase = "done";
            Debug.Log("[R71] opening finished skipped=" + skipped + " why=" + why + " focus=" + focus
                + " real=" + (Time.unscaledTime - t0).ToString("0.00", CultureInfo.InvariantCulture)
                + " sim=" + (ctrl.sim != null ? ctrl.sim.now.ToString("0.00", CultureInfo.InvariantCulture) : "?"));
        }
    }
}
