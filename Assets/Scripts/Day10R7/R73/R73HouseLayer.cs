using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // R7.3 manifest: aligned state overlays (StreamingAssets) + real door thresholds per residence key.
    public sealed class R73Library
    {
        public sealed class Def
        {
            public int idx;
            public Vector4 body;      // l, t, r, b in 1200 canvas px
            public Vector2 door;      // primary threshold, normalized (x from left, y from bottom)
            public float doorW;       // primary door width, normalized
            public readonly List<Vector4> doors = new List<Vector4>(); // x,y,width per door (canonical SE)
            public Vector2 flow;      // canvas px
            public float flowScale;
            public readonly Dictionary<string, Rect> states = new Dictionary<string, Rect>();
        }

        public readonly Dictionary<string, Def> houses = new Dictionary<string, Def>();
        public string LoadError = "";
        static R73Library inst;

        public static R73Library Instance
        {
            get
            {
                if (inst == null) { inst = new R73Library(); inst.Load(); }
                return inst;
            }
        }

        public bool TryGet(string key, out Def def)
        {
            def = null;
            return !string.IsNullOrEmpty(key) && houses.TryGetValue(key, out def);
        }

        void Load()
        {
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "Day10R7/R73/houses.json");
                if (!File.Exists(path)) { LoadError = "missing " + path; return; }
                var root = D10.Json.Obj(D10.Json.Parse(File.ReadAllText(path)));
                var hs = D10.Json.Obj(root != null && root.ContainsKey("houses") ? root["houses"] : null);
                if (hs == null) { LoadError = "no houses"; return; }
                foreach (var kv in hs)
                {
                    var o = D10.Json.Obj(kv.Value);
                    if (o == null) continue;
                    var d = new Def();
                    d.idx = D10.Json.Int(o, "idx");
                    var body = D10.Json.Arr(o.ContainsKey("body") ? o["body"] : null);
                    if (body != null && body.Count >= 4)
                        d.body = new Vector4(F(body[0]), F(body[1]), F(body[2]), F(body[3]));
                    var door = D10.Json.Arr(o.ContainsKey("door") ? o["door"] : null);
                    if (door != null && door.Count >= 2) d.door = new Vector2(F(door[0]), F(door[1]));
                    d.doorW = F(o.ContainsKey("doorW") ? o["doorW"] : null);
                    var doors = D10.Json.Arr(o.ContainsKey("doors") ? o["doors"] : null);
                    if (doors != null)
                    {
                        foreach (object dvo in doors)
                        {
                            var one = D10.Json.Arr(dvo);
                            if (one != null && one.Count >= 2)
                                d.doors.Add(new Vector4(F(one[0]), F(one[1]), one.Count >= 3 ? F(one[2]) : d.doorW, 0f));
                        }
                    }
                    if (d.doors.Count == 0) d.doors.Add(new Vector4(d.door.x, d.door.y, d.doorW, 0f));
                    var flow = D10.Json.Arr(o.ContainsKey("flow") ? o["flow"] : null);
                    if (flow != null && flow.Count >= 2) d.flow = new Vector2(F(flow[0]), F(flow[1]));
                    d.flowScale = F(o.ContainsKey("flowScale") ? o["flowScale"] : null);
                    var st = D10.Json.Obj(o.ContainsKey("states") ? o["states"] : null);
                    if (st != null)
                    {
                        foreach (var sk in st)
                        {
                            var a = D10.Json.Arr(sk.Value);
                            if (a == null || a.Count < 4) continue;
                            d.states[sk.Key] = new Rect(F(a[0]), F(a[1]), F(a[2]), F(a[3]));
                        }
                    }
                    houses[kv.Key] = d;
                }
            }
            catch (Exception e) { LoadError = e.Message; }
            if (LoadError.Length > 0) Debug.LogWarning("[R73] library load: " + LoadError);
        }

        static float F(object o)
        {
            if (o is int i) return i;
            if (o is double d) return (float)d;
            if (o is long l) return l;
            if (o is float f) return f;
            return 0f;
        }
    }

    // R7.3 residence layer: aligned 6-state overlays + R7.2 flow sprite; falls back to R72 layer for uncovered keys.
    public class R73HouseLayer
    {
        public int house;
        public string key = "";
        public bool flip;
        public Vector3 anchor;
        public int baseOrder;
        public bool IsR73 => root != null;

        R72HouseLayer fallback;
        R73Library.Def def;
        R72Art art;

        GameObject root, stateGo, flowGo;
        SpriteRenderer stateSr, flowSr;
        Material flowMat;
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        string curState = "", pendingState = "";
        float settleAt = -1f;
        // flow
        float flowReveal, flowTarget, flowSpeed;
        Vector3 flowBase;
        bool hasFlow;

        public bool Valid => fallback != null ? fallback.Valid : root != null;
        public string CurrentState => curState;
        public string PendingState => pendingState;
        public string Mode => IsR73 ? "r73" : (fallback != null && fallback.Valid ? "r72" : "");

        public R73HouseLayer(R72Art art, int house, string key, string dir, Vector3 anchor, int baseOrder, Transform parent)
        {
            this.art = art; this.house = house; this.key = key ?? ""; this.anchor = anchor; this.baseOrder = baseOrder;
            flip = dir == "SW";
            R73Library.Def d;
            if (R73Library.Instance.TryGet(key, out d) && d.states.Count > 0 && art != null && art.Loaded)
            {
                def = d;
                root = new GameObject("R73House_" + house);
                root.transform.SetParent(parent, false);
                root.transform.position = anchor;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                stateGo = new GameObject("State");
                stateGo.transform.SetParent(root.transform, false);
                stateGo.transform.localPosition = Vector3.zero;
                stateGo.transform.localRotation = Quaternion.identity;
                stateSr = stateGo.AddComponent<SpriteRenderer>();
                stateSr.sortingLayerName = "Building";
                stateSr.sortingOrder = baseOrder + 1;
                stateSr.enabled = false;

                flowGo = new GameObject("Flow");
                flowGo.transform.SetParent(root.transform, false);
                flowGo.transform.localPosition = Vector3.zero;
                flowGo.transform.localRotation = Quaternion.identity;
                flowSr = flowGo.AddComponent<SpriteRenderer>();
                flowSr.sortingLayerName = "Building";
                flowSr.sortingOrder = baseOrder + 3;
                flowMat = new Material(art.flowShader);
                flowMat.SetFloat("_Ripple", 1f);
                flowMat.SetFloat("_DimGlow", 0f);
                flowMat.SetFloat("_RevealRadius", 0f);
                flowMat.SetFloat("_AlphaMul", 1f);
                flowSr.sharedMaterial = flowMat;
                flowSr.enabled = false;
            }
            else
            {
                fallback = new R72HouseLayer(art, house, key, dir, anchor, baseOrder, parent);
            }
        }

        // ---- state content (R73 overlays are cumulative diffs from official art) ----

        public void SetWarn(bool on)
        {
            if (!IsR73) { if (fallback != null) fallback.SetRedWindows(on); return; }
            ShowState(on ? "warn" : null);
        }

        public void Knock(int n)
        {
            if (!IsR73)
            {
                if (fallback == null) return;
                if (n == 1) { fallback.SetDoor("closed", true); fallback.Shake(0.42f, 0.015f); fallback.AnimateFlow("seep", 0.72f, 0.85f, true); }
                else { fallback.SetDoor("bent", true); fallback.Shake(0.52f, 0.028f); fallback.AnimateFlow("pool", 0.92f, 0.95f, true); }
                return;
            }
            if (n == 1) BeginHit("hit1", "leak1", 0.10f);
            else BeginHit("hit2", "leak2", 0.12f);
        }

        void BeginHit(string hit, string settle, float dur)
        {
            GetSprite(settle);
            pendingState = settle;
            settleAt = dur;
            ShowState(hit, keepPending: true);
        }

        public void Break(float shakeDur, float shakeAmp, float speed)
        {
            if (!IsR73)
            {
                if (fallback == null) return;
                fallback.SetRedWindows(true);
                fallback.SetDoor("burst", true);
                fallback.Shake(shakeDur, shakeAmp);
                fallback.AnimateFlow("surge", 0.82f, speed, true);
                return;
            }
            ShowState("open");
            AnimateFlow("surge", 0.82f, speed, true);
        }

        public void Pool()
        {
            if (!IsR73)
            {
                if (fallback == null) return;
                fallback.SetRedWindows(true);
                fallback.SetDoor("closed", true);
                fallback.AnimateFlow("pool", 0.82f, 2.0f, true);
                return;
            }
            if (string.IsNullOrEmpty(curState) || curState == "warn") ShowState("warn");
            AnimateFlow("pool", 0.82f, 2.0f, true);
        }

        public void Spread()
        {
            if (!IsR73) { if (fallback != null) fallback.AnimateFlow("spread", 1f, 1.1f, false); return; }
            AnimateFlow("spread", 1f, 1.1f, false);
        }

        public void Reset()
        {
            if (!IsR73)
            {
                if (fallback == null) return;
                fallback.SetRedWindows(false);
                fallback.SetDoor("closed", false);
                fallback.SetDoorGlow(false);
                fallback.SetFlow(null, 0f);
                return;
            }
            ShowState(null);
            ClearFlow();
        }

        // Direct state for gallery captures; state "base"/null hides overlay.
        public void ShowStateDirect(string state)
        {
            if (!IsR73)
            {
                if (fallback == null) return;
                bool on = !string.IsNullOrEmpty(state) && state != "base";
                fallback.SetRedWindows(on);
                if (state == "open") fallback.SetDoor("burst", true);
                else if (on) fallback.SetDoor("closed", true);
                else fallback.SetDoor("closed", false);
                return;
            }
            ShowState(state == "base" ? null : state);
        }

        public void Shake(float duration, float amp)
        {
            if (!IsR73 && fallback != null) fallback.Shake(duration, amp);
        }

        // ---- R73 overlay internals ----

        void ShowState(string state, bool keepPending = false)
        {
            if (root == null) return;
            if (!keepPending) { pendingState = ""; settleAt = -1f; }
            curState = state ?? "";
            Sprite sp = GetSprite(curState);
            if (sp == null)
            {
                stateSr.enabled = false;
                stateSr.sprite = null;
            }
            else
            {
                Rect r;
                def.states.TryGetValue(curState, out r);
                stateSr.sprite = sp;
                stateSr.enabled = true;
                stateGo.transform.localPosition = R72Cal.PixelLocal(r.x + r.width * 0.5f, r.y + r.height * 0.5f, flip);
                stateGo.transform.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
            }
            PruneSprites();
        }

        Sprite GetSprite(string state)
        {
            if (string.IsNullOrEmpty(state)) return null;
            Sprite sp;
            if (sprites.TryGetValue(state, out sp)) return sp;
            Rect r;
            if (!def.states.TryGetValue(state, out r)) return null;
            string path = Path.Combine(Path.Combine(Application.streamingAssetsPath, "Day10R7/R73"), "houses", def.idx.ToString("00"), state + ".png");
            try
            {
                if (!File.Exists(path)) { Debug.LogWarning("[R73] missing overlay " + path); return null; }
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(path), true)) { UnityEngine.Object.Destroy(tex); return null; }
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.name = "r73_" + key + "_" + state;
                sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 500f, 0, SpriteMeshType.FullRect);
                sp.name = tex.name;
                textures[state] = tex;
                sprites[state] = sp;
                return sp;
            }
            catch (Exception e) { Debug.LogWarning("[R73] overlay load " + key + "/" + state + ": " + e.Message); return null; }
        }

        void PruneSprites()
        {
            if (sprites.Count == 0) return;
            List<string> drop = null;
            foreach (var kv in sprites)
            {
                if (kv.Key == curState || kv.Key == pendingState) continue;
                if (drop == null) drop = new List<string>();
                drop.Add(kv.Key);
            }
            if (drop == null) return;
            for (int i = 0; i < drop.Count; i++) ReleaseState(drop[i]);
        }

        void ReleaseState(string state)
        {
            Sprite sp; Texture2D tex;
            if (sprites.TryGetValue(state, out sp)) { if (sp != null) UnityEngine.Object.Destroy(sp); sprites.Remove(state); }
            if (textures.TryGetValue(state, out tex)) { if (tex != null) UnityEngine.Object.Destroy(tex); textures.Remove(state); }
        }

        void ReleaseAll()
        {
            List<string> keys = new List<string>(sprites.Keys);
            for (int i = 0; i < keys.Count; i++) ReleaseState(keys[i]);
            foreach (var kv in textures) if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value);
            textures.Clear(); sprites.Clear();
        }

        // ---- flow (R7.2 sprite + shader, anchored at the real R7.3 threshold) ----

        public void AnimateFlow(string state, float target01, float speed, bool reset)
        {
            if (!IsR73) { if (fallback != null) fallback.AnimateFlow(state, target01, speed, reset); return; }
            Sprite sp;
            if (string.IsNullOrEmpty(state) || art == null || !art.flowSlices.TryGetValue(state, out sp)) { ClearFlow(); return; }
            if (!hasFlow || flowSr.sprite != sp)
            {
                flowSr.sprite = sp;
                flowSr.enabled = true;
                hasFlow = true;
                flowBase = R72Cal.PixelLocal(def.flow.x, def.flow.y, flip);
                flowGo.transform.localPosition = flowBase;
                flowGo.transform.localRotation = Quaternion.identity;
                float s = def.flowScale;
                flowGo.transform.localScale = new Vector3(flip ? -s : s, s, 1f);
                if (flowMat != null) { flowMat.SetFloat("_Ripple", 1f); flowMat.SetFloat("_DimGlow", 0f); flowMat.SetFloat("_AlphaMul", 1f); }
            }
            if (reset) flowReveal = 0f;
            flowTarget = Mathf.Clamp01(target01);
            flowSpeed = Mathf.Max(0.05f, speed);
            SetFlowReveal(flowReveal);
        }

        void ClearFlow()
        {
            hasFlow = false;
            if (flowSr != null) { flowSr.enabled = false; flowSr.sprite = null; }
        }

        void SetFlowReveal(float reveal01)
        {
            flowReveal = Mathf.Clamp01(reveal01);
            if (flowMat != null) flowMat.SetFloat("_RevealRadius", flowReveal * 1.45f);
        }

        public void SetFlowAlpha(float a)
        {
            if (!IsR73) { if (fallback != null) fallback.SetFlowAlpha(a); return; }
            if (flowMat != null) flowMat.SetFloat("_AlphaMul", Mathf.Clamp01(a));
        }

        public void Tick(float dt)
        {
            if (!IsR73) { if (fallback != null) fallback.Tick(dt); return; }
            if (settleAt > 0f)
            {
                settleAt -= dt;
                if (settleAt <= 0f && !string.IsNullOrEmpty(pendingState))
                {
                    string p = pendingState;
                    ShowState(p);
                }
            }
            if (hasFlow && flowReveal < flowTarget)
            {
                flowReveal = Mathf.MoveTowards(flowReveal, flowTarget, flowSpeed * dt);
                SetFlowReveal(flowReveal);
            }
        }

        public void SetRootVisible(bool on)
        {
            if (IsR73) { if (root != null) root.SetActive(on); }
        }

        public void Hide()
        {
            if (!IsR73) { if (fallback != null) fallback.Hide(); return; }
            if (root != null) root.SetActive(false);
            ClearFlow();
            ReleaseAll();
        }

        public void Dispose()
        {
            if (fallback != null) { fallback.Dispose(); fallback = null; }
            if (root != null) UnityEngine.Object.Destroy(root);
            if (flowMat != null) UnityEngine.Object.Destroy(flowMat);
            ReleaseAll();
            root = null; stateGo = null; flowGo = null; stateSr = null; flowSr = null; flowMat = null;
        }

        public int DoorCount => def != null ? Mathf.Max(1, def.doors.Count) : 0;

        // Real threshold in world space (SE/SW applied); false for fallback keys.
        public bool DoorWorld(out Vector3 world) { return DoorWorld(0, out world); }

        public bool DoorWorld(int doorIdx, out Vector3 world)
        {
            world = anchor;
            if (!IsR73 || def == null) return false;
            Vector4 d = def.doors.Count > 0 ? def.doors[((doorIdx % def.doors.Count) + def.doors.Count) % def.doors.Count] : new Vector4(def.door.x, def.door.y, def.doorW, 0f);
            float u = flip ? 1f - d.x : d.x;
            world = anchor + new Vector3((u - 0.5f) * 2.4f, (d.y - 0.041666668f) * 2.4f, 0f);
            return true;
        }

        public static bool BodyLocalRect(string key, bool flip, out Rect local)
        {
            local = new Rect();
            R73Library.Def def;
            if (R73Library.Instance.TryGet(key, out def))
            {
                float x0 = (def.body.x / 1200f - 0.5f) * 2.4f;
                float x1 = (def.body.z / 1200f - 0.5f) * 2.4f;
                float yTop = ((1f - def.body.y / 1200f) - 0.041666668f) * 2.4f;
                float yBot = ((1f - def.body.w / 1200f) - 0.041666668f) * 2.4f;
                if (flip) { float a = -x1, b = -x0; x0 = a; x1 = b; }
                local = Rect.MinMaxRect(x0, yBot, x1, yTop);
                return true;
            }
            R72Cal cal;
            if (R72Cal.TryGet(key, out cal)) { local = R72Cal.BodyLocal(cal, flip); return true; }
            return false;
        }
    }
}
