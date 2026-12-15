// R55FountainVisual.cs
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class R55FxPoint { public float x; public float y; }
[Serializable] public class R55FxArc { public float sx, sy, ex, ey, h, t, w0, w1, alpha, phase; public int drops, kind; }
[Serializable] public class R55FxVeil { public R55FxPoint[] top; public R55FxPoint[] bottom; public float alpha; }
[Serializable] public class R55FxSplash { public float x, y, size, phase, period, strength; public int tex; }
[Serializable] public class R55FxRipple { public float x, y, rx, ry, alpha, phase, period; }
[Serializable] public class R55FxSparkle { public float x, y, size, phase, period; }
[Serializable] public class R55FxPool { public float x, y, rx, ry; }
[Serializable] public class R55FxPearl { public float x, y, r; }
[Serializable]
public class R55FxLayout
{
    public R55FxArc[] arcs;
    public R55FxArc[] falls;
    public R55FxVeil veil;
    public R55FxSplash[] splashes;
    public R55FxRipple[] ripples;
    public R55FxSparkle[] sparkles;
    public R55FxPool[] pools;
    public R55FxPearl pearl;
}

/// <summary>R55 珍珠喷泉：静态底图 + 池水/水流网格/涟漪/闪点/珍珠辉光，实时水效与预留控制。</summary>
public class R55FountainVisual : MonoBehaviour
{
    private const float FootCenterLocalY = 2.8284271f;
    private const float PearlLocalX = 0f;

    private struct LayerEntry { public Renderer r; public int offset; public bool absolute; }

    private class RippleFx { public SpriteRenderer sr; public R55FxRipple d; public float baseSx, baseSy; }
    private class SplashFx { public SpriteRenderer sr; public R55FxSplash d; public Vector3 basePos; public float baseScale; }
    private class SparkleFx { public SpriteRenderer sr; public R55FxSparkle d; public Vector3 basePos; public float baseScale; }

    private bool initialized;
    private BuildingInstance owner;
    private SpriteRenderer rootSr;
    private R55FxLayout layout;
    private readonly List<LayerEntry> layers = new List<LayerEntry>();
    private readonly List<Material> mats = new List<Material>();
    private readonly List<RippleFx> ripples = new List<RippleFx>();
    private readonly List<SplashFx> splashes = new List<SplashFx>();
    private readonly List<SparkleFx> sparkles = new List<SparkleFx>();
    private Material poolMat, pearlMat, additiveMat, streamMat, veilMat;
    private SpriteRenderer frontSr, pearlSr, pearlGlowSr, pearlBounceSr, groundGlowSr, poolsSr;
    private float flowCurrent = 1f;
    private float flowTime;
    private float localFlow = -1f;
    private bool localColor;
    private Color localPearlColor;
    private float localLight = -1f;
    private Vector3 pearlPos;

    // ---- 后续剧情预留控制接口 ----
    public void SetFlowEnabled(bool on) { SetFlow(on ? 1f : 0f); }
    public void SetFlow(float normalized) { localFlow = Mathf.Clamp01(normalized); }
    public void SetPearlColor(Color c) { localColor = true; localPearlColor = c; }
    public void SetPearlLight(float intensity) { localLight = Mathf.Clamp01(intensity); }
    public void ClearOverrides() { localFlow = -1f; localColor = false; localLight = -1f; }

    public string DebugState()
    {
        Color pc = EffectivePearlColor();
        string extra = "";
        if (rootSr != null) extra += " rootOrder=" + rootSr.sortingOrder;
        if (layers.Count > 0 && layers[0].r != null) extra += " l0=" + layers[0].r.sortingOrder + ":" + layers[0].r.GetType().Name;
        if (poolsSr != null) extra += " poolOrder=" + poolsSr.sortingOrder + " poolMat=" + MatName(poolsSr.sharedMaterial);
        if (frontSr != null) extra += " frontOrder=" + frontSr.sortingOrder + " frontMat=" + MatName(frontSr.sharedMaterial);
        if (groundGlowSr != null) extra += " groundOrder=" + groundGlowSr.sortingOrder + " groundA=" + groundGlowSr.color.a.ToString("0.00") + " groundEn=" + groundGlowSr.enabled;
        if (streamMat != null)
        {
            Texture st = streamMat.GetTexture("_MainTex");
            extra += " streamTex=" + (st != null ? st.name : "null") + " streamA=" + streamMat.GetFloat("_Alpha").ToString("0.00");
        }
        return $"init={initialized} flow={flowCurrent:0.00} pearl=#{ColorUtility.ToHtmlStringRGB(pc)} light={EffectiveLight():0.00} layers={layers.Count} ripples={ripples.Count} splashes={splashes.Count} sparkles={sparkles.Count}{extra}";
    }

    private static string MatName(Material m)
    {
        if (m == null) return "null";
        return m.shader != null ? m.shader.name : m.name;
    }

    public void Initialize(BuildingInstance inst, BuildingData data)
    {
        if (initialized) return;
        initialized = true;
        owner = inst;
        rootSr = GetComponent<SpriteRenderer>();
        if (rootSr == null) return;
        Sprite baseSprite = Resources.Load<Sprite>("R55/Fountain/r55_fountain_base");
        if (baseSprite != null) rootSr.sprite = baseSprite;

        TextAsset ta = Resources.Load<TextAsset>("R55/Fountain/fountain_fx_layout");
        if (ta != null) layout = JsonUtility.FromJson<R55FxLayout>(ta.text);
        if (layout == null) { Debug.LogWarning("[R55] fountain layout missing"); return; }

        int layerId = rootSr.sortingLayerID;
        Material defaultMat = R54RoadStyle.DefaultSpriteMaterial;
        additiveMat = MakeMat("Shaders/R41AdditiveGlow", "R55Additive");
        if (additiveMat != null) additiveMat.SetColor("_Color", Color.white);
        poolMat = MakeMat("Shaders/R55WaterPool", "R55WaterPool");
        pearlMat = MakeMat("Shaders/R55Pearl", "R55Pearl");
        streamMat = MakeMat("Shaders/R55WaterStream", "R55Stream");
        veilMat = MakeMat("Shaders/R55WaterStream", "R55Veil");
        if (veilMat != null)
        {
            veilMat.SetFloat("_SwapUV", 0f);
            veilMat.SetFloat("_AcrossTiling", 1.6f);
            veilMat.SetFloat("_AlongScale", 1.1f);
            veilMat.SetFloat("_Speed", 1.35f);
            veilMat.SetFloat("_Wobble", 0.012f);
            veilMat.SetFloat("_EdgeFade", 0.05f);
            veilMat.SetFloat("_EndFade", 0.12f);
            veilMat.SetFloat("_Alpha", 0.85f);
            veilMat.SetTexture("_MainTex", Tex("R55/FountainFx/veil_strip"));
            veilMat.SetColor("_Color", new Color(0.78f, 0.93f, 1f, 1f));
        }
        if (streamMat != null)
        {
            streamMat.SetFloat("_SwapUV", 1f);
            streamMat.SetFloat("_AcrossTiling", 1f);
            streamMat.SetFloat("_AlongScale", 2.2f);
            streamMat.SetFloat("_Speed", 1.55f);
            streamMat.SetFloat("_Wobble", 0.02f);
            streamMat.SetFloat("_EdgeFade", 0.26f);
            streamMat.SetFloat("_EndFade", 0.14f);
            streamMat.SetTexture("_MainTex", Tex("R55/FountainFx/stream_strip"));
            streamMat.SetColor("_Color", new Color(0.62f, 0.86f, 1f, 1f));
        }

        // 1) 池水层
        poolsSr = AddSprite("Pools", "R55/Fountain/r55_fountain_pools", poolMat != null ? poolMat : defaultMat, layerId, 1);
        if (poolsSr != null) poolsSr.sharedMaterial = poolMat;
        // 2) 水流网格：顶部弧线、细水帘、中段落水
        BuildArcs();
        BuildVeil();
        BuildFalls();
        // 3) 涟漪 / 溅花
        BuildRipples(defaultMat, layerId);
        BuildSplashes(defaultMat, layerId);
        // 4) 前层石雕
        frontSr = AddSprite("Front", "R55/Fountain/r55_fountain_front", defaultMat, layerId, 6);
        // 5) 珍珠与辉光
        float px = layout.pearl != null ? layout.pearl.x : PearlLocalX;
        float py = layout.pearl != null ? layout.pearl.y : 7.67f;
        pearlPos = new Vector3(px, py, 0f);
        pearlSr = AddSprite("Pearl", "R55/Fountain/r55_fountain_pearls", pearlMat != null ? pearlMat : defaultMat, layerId, 7, pearlPos);
        pearlGlowSr = AddAdditiveSprite("PearlGlow", "R55/FountainFx/soft_glow", layerId, 8, pearlPos, new Vector3(1.05f, 1.05f, 1f));
        pearlBounceSr = AddAdditiveSprite("PearlBounce", "R55/FountainFx/soft_glow", layerId, 8, pearlPos + new Vector3(0f, -0.35f, 0f), new Vector3(2.6f, 2.0f, 1f));
        // 6) 闪点
        BuildSparkles(layerId);
        // 7) 地面辉光（独立地面层，低于建筑与道路）
        groundGlowSr = AddAdditiveSprite("PearlGroundGlow", "R55/FountainFx/soft_glow", layerId, 0, new Vector3(0f, FootCenterLocalY, 0f), new Vector3(4.5f, 2.3f, 1f));
        layers.Add(new LayerEntry { r = groundGlowSr, offset = 0, absolute = true });
        groundGlowSr.sortingOrder = R55StreetLamp.PoolOrder;
        // 8) 铺装视觉层
        R55PlazaVisual.Create(inst, FootCenterLocalY);
    }

    private Color EffectivePearlColor()
    {
        return localColor ? localPearlColor : R55FountainControl.PearlColor;
    }

    private float EffectiveLight()
    {
        if (localLight >= 0f) return localLight;
        if (R55FountainControl.PearlLightOverride >= 0f) return Mathf.Clamp01(R55FountainControl.PearlLightOverride);
        float auto = Mathf.Lerp(0.10f, 1.0f, R55DayNight.Night);
        return auto;
    }

    private Material MakeMat(string shaderPath, string name)
    {
        Shader sh = Resources.Load<Shader>(shaderPath);
        if (sh == null) return null;
        Material m = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave };
        mats.Add(m);
        return m;
    }

    private static Texture Tex(string path)
    {
        Sprite s = Resources.Load<Sprite>(path);
        return s != null ? s.texture : null;
    }

    private SpriteRenderer AddSprite(string name, string spritePath, Material mat, int layerId, int offset, Vector3? localPos = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        if (localPos.HasValue) go.transform.localPosition = localPos.Value;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Resources.Load<Sprite>(spritePath);
        if (mat != null) sr.sharedMaterial = mat;
        sr.sortingLayerID = layerId;
        layers.Add(new LayerEntry { r = sr, offset = offset });
        return sr;
    }

    private SpriteRenderer AddAdditiveSprite(string name, string spritePath, int layerId, int offset, Vector3 localPos, Vector3 localScale)
    {
        SpriteRenderer sr = AddSprite(name, spritePath, additiveMat, layerId, offset, localPos);
        sr.transform.localScale = localScale;
        return sr;
    }

    private void OnDestroy()
    {
        foreach (Material m in mats)
            if (m != null) Destroy(m);
    }

    // ---------------- 水流网格 ----------------
    private void BuildArcs()
    {
        if (layout.arcs == null) return;
        foreach (R55FxArc a in layout.arcs)
        {
            const int seg = 18;
            var pts = new List<Vector2>();
            var widths = new List<float>();
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                float x = Mathf.Lerp(a.sx, a.ex, t);
                float y = Mathf.Lerp(a.sy, a.ey, t) + 4f * a.h * t * (1f - t);
                pts.Add(new Vector2(x, y));
                float taper = Mathf.Lerp(a.w0, a.w1, t);
                if (i == 0) taper *= 0.55f;
                if (i == seg) taper *= 0.75f;
                widths.Add(taper);
            }
            AddRibbon("Arc_" + Mathf.RoundToInt(a.phase * 1000f), pts, widths, streamMat, a.alpha * 1.15f, 2);
        }
    }

    private void BuildFalls()
    {
        if (layout.falls == null) return;
        foreach (R55FxArc f in layout.falls)
        {
            int seg = f.kind == 3 ? 16 : 10;
            var pts = new List<Vector2>();
            var widths = new List<float>();
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                float x = Mathf.Lerp(f.sx, f.ex, t);
                float y = Mathf.Lerp(f.sy, f.ey, t) + 4f * f.h * t * (1f - t);
                pts.Add(new Vector2(x, y));
                float w = Mathf.Lerp(f.w0, f.w1, t);
                if (i == 0) w *= 0.8f;
                if (i == seg) w *= 0.7f;
                widths.Add(w);
            }
            AddRibbon("Fall_" + f.kind + "_" + Mathf.RoundToInt(f.phase * 1000f), pts, widths, streamMat, f.alpha * 1.12f, 2);
        }
    }

    private void BuildVeil()
    {
        if (layout.veil == null || layout.veil.top == null || layout.veil.bottom == null) return;
        int n = Mathf.Min(layout.veil.top.Length, layout.veil.bottom.Length);
        if (n < 2) return;
        Vector3[] verts = new Vector3[n * 2];
        Vector2[] uvs = new Vector2[n * 2];
        Color[] cols = new Color[n * 2];
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)(n - 1);
            verts[i * 2] = new Vector3(layout.veil.top[i].x, layout.veil.top[i].y, 0f);
            verts[i * 2 + 1] = new Vector3(layout.veil.bottom[i].x, layout.veil.bottom[i].y, 0f);
            uvs[i * 2] = new Vector2(u, 0f);
            uvs[i * 2 + 1] = new Vector2(u, 1f);
            cols[i * 2] = new Color(1f, 1f, 1f, Mathf.Clamp01(layout.veil.alpha * 2.4f));
            cols[i * 2 + 1] = cols[i * 2];
        }
        int[] tris = new int[(n - 1) * 6];
        for (int i = 0; i < n - 1; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            int ti = i * 6;
            tris[ti] = a; tris[ti + 1] = c; tris[ti + 2] = b;
            tris[ti + 3] = b; tris[ti + 4] = c; tris[ti + 5] = d;
        }
        Mesh mesh = new Mesh { name = "R55Veil" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        AddMesh("Veil", mesh, veilMat, 2);
    }

    private void AddRibbon(string name, List<Vector2> pts, List<float> halfWidths, Material mat, float alpha, int offset)
    {
        int n = pts.Count;
        if (n < 2) return;
        Vector3[] verts = new Vector3[n * 2];
        Vector2[] uvs = new Vector2[n * 2];
        Color[] cols = new Color[n * 2];
        float total = 0f;
        float[] cum = new float[n];
        for (int i = 1; i < n; i++)
        {
            total += Vector2.Distance(pts[i - 1], pts[i]);
            cum[i] = total;
        }
        total = Mathf.Max(0.0001f, total);
        for (int i = 0; i < n; i++)
        {
            Vector2 prev = pts[Mathf.Max(0, i - 1)];
            Vector2 next = pts[Mathf.Min(n - 1, i + 1)];
            Vector2 tan = (next - prev).normalized;
            if (tan.sqrMagnitude < 1e-6f) tan = Vector2.up;
            Vector2 nor = new Vector2(-tan.y, tan.x);
            float hw = Mathf.Max(0.004f, halfWidths[i]);
            verts[i * 2] = new Vector3(pts[i].x + nor.x * hw, pts[i].y + nor.y * hw, 0f);
            verts[i * 2 + 1] = new Vector3(pts[i].x - nor.x * hw, pts[i].y - nor.y * hw, 0f);
            float v = cum[i] / total;
            uvs[i * 2] = new Vector2(0f, v);
            uvs[i * 2 + 1] = new Vector2(1f, v);
            cols[i * 2] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            cols[i * 2 + 1] = cols[i * 2];
        }
        int[] tris = new int[(n - 1) * 6];
        for (int i = 0; i < n - 1; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            int ti = i * 6;
            tris[ti] = a; tris[ti + 1] = c; tris[ti + 2] = b;
            tris[ti + 3] = b; tris[ti + 4] = c; tris[ti + 5] = d;
        }
        Mesh mesh = new Mesh { name = "R55" + name };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        AddMesh(name, mesh, mat, offset);
    }

    private void AddMesh(string name, Mesh mesh, Material mat, int offset)
    {
        if (mat == null) return;
        var go = new GameObject("Mesh_" + name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.sortingLayerID = rootSr.sortingLayerID;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        layers.Add(new LayerEntry { r = mr, offset = offset });
    }

    // ---------------- 点状水效 ----------------
    private void BuildRipples(Material defaultMat, int layerId)
    {
        if (layout.ripples == null) return;
        Sprite ring = Resources.Load<Sprite>("R55/FountainFx/ripple_ring");
        if (ring == null) return;
        Vector2 sz = ring.bounds.size;
        foreach (R55FxRipple r in layout.ripples)
        {
            var go = new GameObject("Ripple");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(r.x, r.y, 0f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ring;
            sr.sharedMaterial = defaultMat;
            sr.sortingLayerID = layerId;
            layers.Add(new LayerEntry { r = sr, offset = 3 });
            ripples.Add(new RippleFx
            {
                sr = sr, d = r,
                baseSx = (r.rx * 2f) / Mathf.Max(0.01f, sz.x),
                baseSy = (r.ry * 2f) / Mathf.Max(0.01f, sz.y)
            });
        }
    }

    private void BuildSplashes(Material defaultMat, int layerId)
    {
        if (layout.splashes == null) return;
        Sprite[] sprites = new Sprite[3];
        for (int i = 0; i < 3; i++) sprites[i] = Resources.Load<Sprite>("R55/FountainFx/splash_" + i);
        foreach (R55FxSplash s in layout.splashes)
        {
            Sprite sp = sprites[Mathf.Abs(s.tex) % 3];
            if (sp == null) continue;
            var go = new GameObject("Splash");
            go.transform.SetParent(transform, false);
            Vector3 bp = new Vector3(s.x, s.y, 0f);
            go.transform.localPosition = bp;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sharedMaterial = defaultMat;
            sr.sortingLayerID = layerId;
            layers.Add(new LayerEntry { r = sr, offset = 3 });
            splashes.Add(new SplashFx
            {
                sr = sr, d = s, basePos = bp,
                baseScale = (Mathf.Max(0.1f, s.size) * 2.1f) / Mathf.Max(0.01f, sp.bounds.size.x)
            });
        }
    }

    private void BuildSparkles(int layerId)
    {
        if (layout.sparkles == null) return;
        Sprite[] sprites = { Resources.Load<Sprite>("R55/FountainFx/sparkle_0"), Resources.Load<Sprite>("R55/FountainFx/sparkle_1") };
        int idx = 0;
        foreach (R55FxSparkle s in layout.sparkles)
        {
            Sprite sp = sprites[idx++ % 2];
            if (sp == null) continue;
            var go = new GameObject("Sparkle");
            go.transform.SetParent(transform, false);
            Vector3 bp = new Vector3(s.x, s.y, 0f);
            go.transform.localPosition = bp;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sharedMaterial = additiveMat;
            sr.sortingLayerID = layerId;
            layers.Add(new LayerEntry { r = sr, offset = 9 });
            sparkles.Add(new SparkleFx
            {
                sr = sr, d = s, basePos = bp,
                baseScale = (Mathf.Max(0.08f, s.size) * 1.7f) / Mathf.Max(0.01f, sp.bounds.size.x)
            });
        }
    }

    // ---------------- 每帧更新 ----------------
    private void LateUpdate()
    {
        if (!initialized || rootSr == null) return;

        float targetFlow = localFlow >= 0f ? localFlow : R55FountainControl.Flow;
        flowCurrent = Mathf.MoveTowards(flowCurrent, targetFlow, Time.deltaTime / 0.55f);
        flowTime += Time.deltaTime * flowCurrent;
        float fxVis = Mathf.Clamp01(flowCurrent * 1.15f);

        Color pearlColor = EffectivePearlColor();
        float light = EffectiveLight();
        Shader.SetGlobalColor("_R55PearlColor", pearlColor);

        int baseOrder = -(int)(rootSr.bounds.min.y * 100f);
        rootSr.sortingOrder = baseOrder;
        foreach (LayerEntry e in layers)
        {
            if (e.r == null) continue;
            e.r.sortingOrder = e.absolute ? R55StreetLamp.PoolOrder : baseOrder + e.offset;
        }

        foreach (Material m in mats)
        {
            if (m == null) continue;
            if (m.HasProperty("_Flow")) m.SetFloat("_Flow", flowCurrent);
        }
        if (poolMat != null)
        {
            poolMat.SetColor("_PearlTint", pearlColor);
            poolMat.SetFloat("_PearlGlow", light * 0.62f);
        }
        if (pearlMat != null)
        {
            pearlMat.SetFloat("_PearlTintAmount", Mathf.Lerp(0.10f, 0.55f, R55DayNight.Night) + (localColor ? 0.25f : 0f));
            pearlMat.SetFloat("_PearlGlow", 0.12f + light * 0.85f);
        }
        if (streamMat != null) streamMat.SetFloat("_Alpha", 0.95f * fxVis);
        if (veilMat != null) veilMat.SetFloat("_Alpha", 1.00f * fxVis);
        if (poolsSr != null)
            poolsSr.color = Color.white;

        // ripples
        foreach (RippleFx rf in ripples)
        {
            float ph = Mathf.Repeat(flowTime / Mathf.Max(0.2f, rf.d.period) + rf.d.phase, 1f);
            float e = ph / 0.86f;
            float sc = Mathf.Lerp(0.22f, 1f, 1f - (1f - Mathf.Clamp01(e)) * (1f - Mathf.Clamp01(e)));
            float env = Mathf.Sin(Mathf.Clamp01(e) * Mathf.PI);
            rf.sr.transform.localScale = new Vector3(rf.baseSx * sc, rf.baseSy * sc, 1f);
            Color c = new Color(1f, 1f, 1f, Mathf.Clamp01(rf.d.alpha * 1.75f * env * fxVis));
            rf.sr.color = c;
            rf.sr.enabled = c.a > 0.004f;
        }
        // splashes
        foreach (SplashFx sf in splashes)
        {
            float ph = Mathf.Repeat(flowTime / Mathf.Max(0.3f, sf.d.period) + sf.d.phase, 1f);
            float env = ph < 0.22f ? ph / 0.22f : Mathf.Pow(1f - (ph - 0.22f) / 0.78f, 1.7f);
            float eOut = 1f - (1f - ph) * (1f - ph);
            float sc = sf.baseScale * (0.7f + 0.55f * eOut);
            sf.sr.transform.localScale = new Vector3(sc, sc, 1f);
            sf.sr.transform.localPosition = sf.basePos + new Vector3(0f, 0.03f * ph, 0f);
            float a = Mathf.Clamp01(sf.d.strength * env * 1.05f * fxVis);
            sf.sr.color = new Color(0.94f, 0.99f, 1f, a);
            sf.sr.enabled = a > 0.004f;
        }
        // sparkles
        float sun = DayLighting.SunStrength;
        float sparkleStrength = Mathf.Lerp(0.18f, 1f, sun);
        Color sc0 = Color.Lerp(pearlColor, new Color(1f, 0.97f, 0.86f, 1f), Mathf.Clamp01(sun * 1.2f + 0.2f));
        foreach (SparkleFx kf in sparkles)
        {
            float tw = Mathf.Sin(flowTime * (Mathf.PI * 2f / Mathf.Max(0.8f, kf.d.period)) + kf.d.phase * Mathf.PI * 2f);
            float glint = Mathf.Pow(Mathf.Max(0f, tw), 7f);
            float sc = kf.baseScale * (0.75f + 0.35f * glint);
            kf.sr.transform.localScale = new Vector3(sc, sc, 1f);
            Color c = sc0;
            c.a = Mathf.Clamp01(glint * 0.9f * sparkleStrength * Mathf.Lerp(0.35f, 1f, flowCurrent));
            kf.sr.color = c;
            kf.sr.enabled = c.a > 0.004f;
        }
        // pearl glow + ground light
        if (pearlGlowSr != null)
        {
            pearGlowSet(pearlGlowSr, pearlColor, Mathf.Clamp01(0.06f + 0.42f * light));
        }
        if (pearlBounceSr != null)
        {
            pearGlowSet(pearlBounceSr, pearlColor, Mathf.Clamp01(0.03f + 0.22f * light));
        }
        if (groundGlowSr != null)
        {
            pearGlowSet(groundGlowSr, pearlColor, Mathf.Clamp01(0.02f + 0.38f * light));
        }
    }

    private static void pearGlowSet(SpriteRenderer sr, Color pearl, float alpha)
    {
        Color gc = Color.Lerp(pearl, Color.white, 0.25f);
        gc.a = alpha;
        sr.color = gc;
        sr.enabled = alpha > 0.004f;
    }
}
