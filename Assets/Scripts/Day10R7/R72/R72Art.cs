using System;
using System.Collections.Generic;
using UnityEngine;

namespace Day10R7
{
    // R7.2 house/flow atlas slices + per-house calibrated overlay layers.
    public class R72Art : IDisposable
    {
        public const float Ppu = 500f;
        public const float HouseWorld = 2.4f;
        public const float PivotY = 0.041666668f;
        public Texture2D houseTex, flowTex;
        public Shader flowShader;
        public readonly Dictionary<string, Sprite> houseSlices = new Dictionary<string, Sprite>();
        public readonly Dictionary<string, Sprite> flowSlices = new Dictionary<string, Sprite>();
        public bool Loaded { get; private set; }
        public string LoadError = "";

        public R72Art()
        {
            houseTex = Resources.Load<Texture2D>("Day10R7/R72/HouseAtlas");
            flowTex = Resources.Load<Texture2D>("Day10R7/R72/FlowAtlas");
            flowShader = Resources.Load<Shader>("Shaders/R72Flow");
            if (houseTex == null || flowTex == null || flowShader == null)
            {
                LoadError = "house=" + (houseTex != null) + " flow=" + (flowTex != null) + " shader=" + (flowShader != null);
                return;
            }
            BuildSlices(houseTex, true, houseSlices);
            BuildSlices(flowTex, false, flowSlices);
            Loaded = houseSlices.Count == 4 && flowSlices.Count == 4;
            if (!Loaded) LoadError = "slices incomplete";
        }

        static void BuildSlices(Texture2D atlas, bool house, Dictionary<string, Sprite> into)
        {
            float w = atlas.width * 0.5f, h = atlas.height * 0.5f;
            Action<string, int, int, float, float> add = (id, col, row, x, y) =>
            {
                Rect rect = new Rect(col * w, (1 - row) * h, w, h);
                Vector2 pivot = new Vector2(x / 627f - col, 1f + row - y / 627f);
                Sprite s = Sprite.Create(atlas, rect, pivot, Ppu, 0, SpriteMeshType.FullRect);
                s.name = id;
                into[id] = s;
            };
            if (house)
            {
                add("redWindow", 0, 0, 333, 286);
                add("closed", 1, 0, 936, 538);
                add("bent", 0, 1, 319, 1140);
                add("burst", 1, 1, 878, 1100);
            }
            else
            {
                add("seep", 0, 0, 58, 298);
                add("pool", 1, 0, 677, 280);
                add("surge", 0, 1, 44, 844);
                add("spread", 1, 1, 682, 906);
            }
        }

        public void Dispose()
        {
            foreach (var kv in houseSlices) if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value);
            foreach (var kv in flowSlices) if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value);
            houseSlices.Clear(); flowSlices.Clear();
        }
    }

    public class R72Cal
    {
        public Vector2 doorClosed, doorBent, doorBurst, doorScaleC, doorScaleB, doorScaleBu;
        public Vector2[] windows;
        public float[] windowScale;
        public Vector2 flow;
        public float flowScale;
        public Vector4 bodyPx; // left, top, right, bottom in 1200 atlas pixels

        static readonly Dictionary<string, R72Cal> Map = Build();
        static Dictionary<string, R72Cal> Build()
        {
            var m = new Dictionary<string, R72Cal>();
            m["base_r54_blue_house"] = new R72Cal
            {
                doorClosed = new Vector2(429, 886), doorBent = new Vector2(429, 886), doorBurst = new Vector2(429, 881),
                doorScaleC = Vector2.one * 0.295f, doorScaleB = Vector2.one * 0.295f, doorScaleBu = Vector2.one * 0.295f,
                windows = new[] { new Vector2(515, 817), new Vector2(614, 817) },
                windowScale = new[] { 0.27f, 0.27f },
                flow = new Vector2(400, 898), flowScale = 0.34f,
                bodyPx = new Vector4(176, 443, 1026, 1148)
            };
            m["base_r54_green_house"] = new R72Cal
            {
                doorClosed = new Vector2(421, 816), doorBent = new Vector2(421, 816), doorBurst = new Vector2(421, 806),
                doorScaleC = Vector2.one * 0.21f, doorScaleB = Vector2.one * 0.21f, doorScaleBu = Vector2.one * 0.21f,
                windows = new[] { new Vector2(541, 797), new Vector2(787, 808) },
                windowScale = new[] { 0.24f, 0.25f },
                flow = new Vector2(398, 832), flowScale = 0.25f,
                bodyPx = new Vector4(180, 437, 1030, 1147)
            };
            m["base_r54_garden_house"] = new R72Cal
            {
                doorClosed = new Vector2(385, 810), doorBent = new Vector2(385, 810), doorBurst = new Vector2(385, 805),
                doorScaleC = new Vector2(0.40f, 0.27f), doorScaleB = new Vector2(0.40f, 0.27f), doorScaleBu = new Vector2(0.40f, 0.27f),
                windows = new[] { new Vector2(537, 762), new Vector2(618, 762), new Vector2(698, 762) },
                windowScale = new[] { 0.26f, 0.26f, 0.26f },
                flow = new Vector2(350, 827), flowScale = 0.31f,
                bodyPx = new Vector4(33, 187, 1167, 1142)
            };
            m["base_r53_warp04"] = new R72Cal
            {
                // R12.1.3: 院墙木门门槛修正（原坐标落在屋顶）
                doorClosed = new Vector2(870, 986), doorBent = new Vector2(870, 986), doorBurst = new Vector2(870, 978),
                doorScaleC = Vector2.one * 0.315f, doorScaleB = Vector2.one * 0.315f, doorScaleBu = Vector2.one * 0.315f,
                windows = new[] { new Vector2(325, 632), new Vector2(618, 718), new Vector2(825, 684) },
                windowScale = new[] { 0.28f, 0.29f, 0.29f },
                flow = new Vector2(870, 986), flowScale = 0.28f,
                bodyPx = new Vector4(26, 301, 1175, 1148)
            };
            m["base_ta_resident_02"] = new R72Cal
            {
                doorClosed = new Vector2(548, 998), doorBent = new Vector2(548, 998), doorBurst = new Vector2(548, 986),
                doorScaleC = Vector2.one * 0.255f, doorScaleB = Vector2.one * 0.255f, doorScaleBu = Vector2.one * 0.255f,
                windows = new[] { new Vector2(450, 892), new Vector2(640, 915), new Vector2(735, 888) },
                windowScale = new[] { 0.28f, 0.30f, 0.30f },
                flow = new Vector2(515, 1016), flowScale = 0.29f,
                bodyPx = new Vector4(317, 201, 883, 1150)
            };
            return m;
        }

        public static bool TryGet(string key, out R72Cal cal)
        {
            cal = null;
            return !string.IsNullOrEmpty(key) && Map.TryGetValue(key, out cal);
        }

        // World rect (relative to house anchor) of the opaque house body, mirrored for SW.
        public static Rect BodyLocal(R72Cal cal, bool flip)
        {
            float x0 = (cal.bodyPx.x / 1200f - 0.5f) * 2.4f;
            float x1 = (cal.bodyPx.z / 1200f - 0.5f) * 2.4f;
            float yTop = ((1f - cal.bodyPx.y / 1200f) - 0.041666668f) * 2.4f;
            float yBot = ((1f - cal.bodyPx.w / 1200f) - 0.041666668f) * 2.4f;
            if (flip) { float a = -x1, b = -x0; x0 = a; x1 = b; }
            return Rect.MinMaxRect(x0, yBot, x1, yTop);
        }

        public static Vector3 PixelLocal(float px, float py, bool flip)
        {
            float x = (px / 1200f - 0.5f) * 2.4f;
            if (flip) x = -x;
            float y = ((1f - py / 1200f) - 0.041666668f) * 2.4f;
            return new Vector3(x, y, 0f);
        }
    }

    public class R72HouseLayer
    {
        public int house;
        public string key;
        public bool flip;
        public Vector3 anchor;
        public int baseOrder;
        R72Art art;
        R72Cal cal;
        GameObject root;
        SpriteRenderer[] winSr;
        GameObject winRoot;
        SpriteRenderer doorSr;
        Material doorMat;
        GameObject doorGo;
        Vector3 doorBase;
        SpriteRenderer flowSr;
        Material flowMat;
        GameObject flowGo;
        Vector3 flowBase;
        float dimGlow;
        float shakeDur, shakeT, shakeAmp;
        float flowReveal, flowTarget, flowSpeed;
        bool hasDoor, hasFlow;

        public bool Valid => root != null;

        public R72HouseLayer(R72Art art, int house, string key, string dir, Vector3 anchor, int baseOrder, Transform parent)
        {
            this.art = art; this.house = house; this.key = key; this.anchor = anchor; this.baseOrder = baseOrder;
            if (art == null || !art.Loaded || !R72Cal.TryGet(key, out cal)) { cal = null; return; }
            flip = dir == "SW";
            root = new GameObject("R72House_" + house);
            root.transform.SetParent(parent, false);
            root.transform.position = anchor;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            winRoot = new GameObject("RedWindows");
            winRoot.transform.SetParent(root.transform, false);
            winRoot.transform.localPosition = Vector3.zero;
            winSr = new SpriteRenderer[cal.windows.Length];
            for (int i = 0; i < cal.windows.Length; i++)
            {
                var go = new GameObject("W" + i);
                go.transform.SetParent(winRoot.transform, false);
                go.transform.localPosition = R72Cal.PixelLocal(cal.windows[i].x, cal.windows[i].y, flip);
                float s = cal.windowScale[i];
                go.transform.localScale = new Vector3(flip ? -s : s, s, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = art.houseSlices["redWindow"];
                sr.sortingLayerName = "Building";
                sr.sortingOrder = baseOrder + 1;
                sr.enabled = false;
                winSr[i] = sr;
            }
            winRoot.SetActive(false);

            doorGo = new GameObject("Door");
            doorGo.transform.SetParent(root.transform, false);
            doorGo.transform.localPosition = Vector3.zero;
            doorSr = doorGo.AddComponent<SpriteRenderer>();
            doorSr.sortingLayerName = "Building";
            doorSr.sortingOrder = baseOrder + 2;
            doorMat = new Material(art.flowShader);
            doorMat.SetFloat("_Ripple", 0f);
            doorMat.SetFloat("_DimGlow", 1f);
            doorMat.SetFloat("_RevealRadius", 50f);
            doorMat.SetFloat("_AlphaMul", 1f);
            doorSr.sharedMaterial = doorMat;
            doorSr.enabled = false;

            flowGo = new GameObject("Flow");
            flowGo.transform.SetParent(root.transform, false);
            flowGo.transform.localPosition = Vector3.zero;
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

        public void SetRedWindows(bool on)
        {
            if (winRoot == null) return;
            if (winRoot.activeSelf != on) winRoot.SetActive(on);
            if (winSr != null) for (int i = 0; i < winSr.Length; i++) if (winSr[i] != null) winSr[i].enabled = on;
            if (on) winRoot.transform.SetAsLastSibling();
        }

        public void SetDoor(string state, bool redGlow)
        {
            if (doorSr == null) return;
            if (string.IsNullOrEmpty(state)) { doorSr.enabled = false; hasDoor = false; return; }
            Sprite sp;
            if (!art.houseSlices.TryGetValue(state, out sp)) { doorSr.enabled = false; return; }
            Vector2 tp = state == "closed" ? cal.doorClosed : state == "bent" ? cal.doorBent : cal.doorBurst;
            Vector2 sc = state == "closed" ? cal.doorScaleC : state == "bent" ? cal.doorScaleB : cal.doorScaleBu;
            doorSr.sprite = sp;
            doorSr.enabled = true;
            hasDoor = true;
            doorBase = R72Cal.PixelLocal(tp.x, tp.y, flip);
            doorGo.transform.localPosition = doorBase;
            doorGo.transform.localRotation = Quaternion.identity;
            doorGo.transform.localScale = new Vector3(flip ? -sc.x : sc.x, sc.y, 1f);
            dimGlow = redGlow ? 0f : 1f;
            if (doorMat != null) doorMat.SetFloat("_DimGlow", dimGlow);
        }

        public void SetDoorGlow(bool redGlow)
        {
            dimGlow = redGlow ? 0f : 1f;
            if (doorMat != null) doorMat.SetFloat("_DimGlow", dimGlow);
        }

        public void SetFlow(string state, float reveal01, float ripple = 1f)
        {
            if (flowSr == null) return;
            if (string.IsNullOrEmpty(state)) { flowSr.enabled = false; hasFlow = false; return; }
            Sprite sp;
            if (!art.flowSlices.TryGetValue(state, out sp)) { flowSr.enabled = false; return; }
            flowSr.sprite = sp;
            flowSr.enabled = true;
            hasFlow = true;
            flowBase = R72Cal.PixelLocal(cal.flow.x, cal.flow.y, flip);
            flowGo.transform.localPosition = flowBase;
            flowGo.transform.localRotation = Quaternion.identity;
            float s = cal.flowScale;
            flowGo.transform.localScale = new Vector3(flip ? -s : s, s, 1f);
            flowReveal = Mathf.Clamp01(reveal01);
            flowTarget = flowReveal;
            SetFlowReveal(flowReveal);
            if (flowMat != null)
            {
                flowMat.SetFloat("_Ripple", ripple);
                flowMat.SetFloat("_DimGlow", 0f);
            }
        }

        public void AnimateFlow(string state, float target01, float speed, bool reset)
        {
            if (flowSr == null) return;
            Sprite sp;
            if (string.IsNullOrEmpty(state) || !art.flowSlices.TryGetValue(state, out sp)) { flowSr.enabled = false; hasFlow = false; return; }
            if (!hasFlow || flowSr.sprite != sp)
            {
                flowSr.sprite = sp;
                flowSr.enabled = true;
                hasFlow = true;
                flowBase = R72Cal.PixelLocal(cal.flow.x, cal.flow.y, flip);
                flowGo.transform.localPosition = flowBase;
                flowGo.transform.localRotation = Quaternion.identity;
                float s = cal.flowScale;
                flowGo.transform.localScale = new Vector3(flip ? -s : s, s, 1f);
                if (flowMat != null) { flowMat.SetFloat("_Ripple", 1f); flowMat.SetFloat("_DimGlow", 0f); flowMat.SetFloat("_AlphaMul", 1f); }
            }
            if (reset) flowReveal = 0f;
            flowTarget = Mathf.Clamp01(target01);
            flowSpeed = Mathf.Max(0.05f, speed);
            SetFlowReveal(flowReveal);
        }

        public void SetFlowReveal(float reveal01)
        {
            flowReveal = Mathf.Clamp01(reveal01);
            if (flowMat != null) flowMat.SetFloat("_RevealRadius", flowReveal * 1.45f);
        }

        public void SetFlowAlpha(float a)
        {
            if (flowMat != null) flowMat.SetFloat("_AlphaMul", Mathf.Clamp01(a));
        }

        public void Shake(float duration, float amp)
        {
            shakeDur = Mathf.Max(0.05f, duration);
            shakeT = shakeDur;
            shakeAmp = amp;
        }

        public void Tick(float dt)
        {
            if (hasFlow && flowReveal < flowTarget)
            {
                flowReveal = Mathf.MoveTowards(flowReveal, flowTarget, flowSpeed * dt);
                SetFlowReveal(flowReveal);
            }
            if (doorSr == null || !hasDoor) { shakeT = 0f; return; }
            if (shakeT > 0f)
            {
                shakeT = Mathf.Max(0f, shakeT - dt);
                float age = shakeDur - shakeT;
                float k = shakeT / shakeDur;
                float off = Mathf.Sin(age * 78f) * shakeAmp * k;
                float rot = Mathf.Sin(age * 63f + 0.6f) * shakeAmp * 160f * k;
                doorGo.transform.localPosition = doorBase + new Vector3(off, 0f, 0f);
                doorGo.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
                if (shakeT <= 0f)
                {
                    doorGo.transform.localPosition = doorBase;
                    doorGo.transform.localRotation = Quaternion.identity;
                }
            }
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        public void Dispose()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            if (doorMat != null) UnityEngine.Object.Destroy(doorMat);
            if (flowMat != null) UnityEngine.Object.Destroy(flowMat);
            root = null;
        }
    }
}
