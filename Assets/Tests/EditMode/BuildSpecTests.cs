// BuildSpecTests.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>R11.6 建筑占地规格回归：按场景真实等距网格动态检验全部正式目录的贴图/碰撞盒/接地轮廓/规则与占位消除。</summary>
public class BuildSpecTests
{
    private const float CellPx = 70.710678f;
    private const float HalfCellPx = 35.355339f;
    private const float AnchorPxX = 600f;
    private const float AnchorPxYTop = 1150f;
    private const float CanvasPx = 1200f;
    private const float TolW = 0.05f;
    private const float TolD = 0.05f;
    private const float TolCenter = 0.15f;
    private const float TolOverflow = 0.15f;
    private const float IouRect = 0.90f;
    private const float IouOrganic = 0.75f;
    private const float BenchIouMin = 0.30f;
    private const float MaxUpscale = 4f / 3f;
    private const float Eps = 0.003f;

    private static GridSystem grid;
    private static GameObject gridRoot;
    private static readonly FieldInfo RawSpriteField = typeof(R114VisualFit).GetField("rawSprite", BindingFlags.NonPublic | BindingFlags.Instance);

    private class Metrics
    {
        public float u0, v0, u1, v1, W, D, werr, derr, center, maxOverflow, iou, iouMin;
    }

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        R114VisualFit.InspectorOriginal = false;
        R113BuildSceneGrid();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        if (gridRoot != null) UnityEngine.Object.DestroyImmediate(gridRoot);
        gridRoot = null;
        grid = null;
    }

    // 读取 SampleScene 中 BuildManager 的真实网格参数与父级变换
    private static void R113BuildSceneGrid()
    {
        const string scenePath = "Assets/Scenes/SampleScene.unity";
        string text = File.ReadAllText(scenePath).Replace("\r\n", "\n").Replace("\r", "\n");
        string meta = File.ReadAllText("Assets/Scripts/BuildManager.cs.meta");
        string guid = Regex.Match(meta, @"guid:\s*([0-9a-f]+)").Groups[1].Value;
        int gi = text.IndexOf(guid, StringComparison.Ordinal);
        Assert.Greater(gi, 0, "SampleScene 未找到 BuildManager");
        int bs = text.LastIndexOf("--- !u!", gi, StringComparison.Ordinal);
        int be = text.IndexOf("\n--- !u!", gi, StringComparison.Ordinal);
        string bmBlock = text.Substring(bs, be - bs);
        int w = int.Parse(Regex.Match(bmBlock, @"gridWidth:\s*(\d+)").Groups[1].Value);
        int h = int.Parse(Regex.Match(bmBlock, @"gridHeight:\s*(\d+)").Groups[1].Value);
        float cell = float.Parse(Regex.Match(bmBlock, @"cellSize:\s*([\d.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
        Match om = Regex.Match(bmBlock, @"gridOrigin:\s*\{x:\s*([-\d.]+),\s*y:\s*([-\d.]+),\s*z:\s*([-\d.]+)\}");
        Vector3 origin = new Vector3(F(om.Groups[1].Value), F(om.Groups[2].Value), F(om.Groups[3].Value));
        string goId = Regex.Match(bmBlock, @"m_GameObject:\s*\{fileID:\s*(\d+)\}").Groups[1].Value;
        string trHeader = "--- !u!4 &";
        string bmTr = FindBlockByGo(text, trHeader, goId);
        Assert.IsFalse(string.IsNullOrEmpty(bmTr), "未找到 BuildManager Transform");

        var chain = new List<string> { bmTr };
        string father = Regex.Match(bmTr, @"m_Father:\s*\{fileID:\s*(-?\d+)\}").Groups[1].Value;
        while (father != "0")
        {
            string pb = FindBlock(text, trHeader, father);
            Assert.IsFalse(string.IsNullOrEmpty(pb), "父级 Transform 缺失 " + father);
            chain.Add(pb);
            father = Regex.Match(pb, @"m_Father:\s*\{fileID:\s*(-?\d+)\}").Groups[1].Value;
        }
        gridRoot = new GameObject("R116SceneGrid");
        Transform cur = gridRoot.transform;
        Transform bmT = null;
        for (int i = chain.Count - 1; i >= 0; i--)
        {
            var go = new GameObject("grid_" + i);
            go.transform.SetParent(cur, false);
            ApplyTrs(go.transform, chain[i]);
            cur = go.transform;
            bmT = go.transform;
        }
        grid = new GridSystem(w, h, cell, origin, bmT, null);
    }

    private static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

    private static string FindBlock(string text, string headerPrefix, string id)
    {
        int idx = text.IndexOf(headerPrefix + id + "\n", StringComparison.Ordinal);
        if (idx < 0) return null;
        int end = text.IndexOf("\n--- !u!", idx + 1, StringComparison.Ordinal);
        return end < 0 ? text.Substring(idx) : text.Substring(idx, end - idx);
    }

    private static string FindBlockByGo(string text, string headerPrefix, string goId)
    {
        int pos = 0;
        while (true)
        {
            int idx = text.IndexOf(headerPrefix, pos, StringComparison.Ordinal);
            if (idx < 0) return null;
            int end = text.IndexOf("\n--- !u!", idx + 1, StringComparison.Ordinal);
            string block = end < 0 ? text.Substring(idx) : text.Substring(idx, end - idx);
            if (block.IndexOf("m_GameObject: {fileID: " + goId + "}", StringComparison.Ordinal) >= 0) return block;
            pos = idx + 1;
        }
    }

    private static void ApplyTrs(Transform t, string block)
    {
        Match p = Regex.Match(block, @"m_LocalPosition:\s*\{x:\s*([-\d.eE]+),\s*y:\s*([-\d.eE]+),\s*z:\s*([-\d.eE]+)\}");
        Match r = Regex.Match(block, @"m_LocalRotation:\s*\{x:\s*([-\d.eE]+),\s*y:\s*([-\d.eE]+),\s*z:\s*([-\d.eE]+),\s*w:\s*([-\d.eE]+)\}");
        Match s = Regex.Match(block, @"m_LocalScale:\s*\{x:\s*([-\d.eE]+),\s*y:\s*([-\d.eE]+),\s*z:\s*([-\d.eE]+)\}");
        if (p.Success) t.localPosition = new Vector3(F(p.Groups[1].Value), F(p.Groups[2].Value), F(p.Groups[3].Value));
        if (r.Success) t.localRotation = new Quaternion(F(r.Groups[1].Value), F(r.Groups[2].Value), F(r.Groups[3].Value), F(r.Groups[4].Value));
        if (s.Success) t.localScale = new Vector3(F(s.Groups[1].Value), F(s.Groups[2].Value), F(s.Groups[3].Value));
    }

    // ---------------------------------------------------------------- 几何

    private static float SignedArea(List<Vector2> p)
    {
        float s = 0f;
        for (int i = 0; i < p.Count; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % p.Count];
            s += a.x * b.y - b.x * a.y;
        }
        return s * 0.5f;
    }

    private static float PolyArea(List<Vector2> p)
    {
        if (p == null || p.Count < 3) return 0f;
        return Mathf.Abs(SignedArea(p));
    }

    // Sutherland–Hodgman，clip 为凸多边形
    private static List<Vector2> ClipPoly(List<Vector2> subject, List<Vector2> clip)
    {
        if (subject == null || clip == null || subject.Count < 3 || clip.Count < 3) return new List<Vector2>();
        if (SignedArea(clip) < 0f)
        {
            clip = new List<Vector2>(clip);
            clip.Reverse();
        }
        var output = new List<Vector2>(subject);
        for (int i = 0; i < clip.Count && output.Count > 0; i++)
        {
            Vector2 a = clip[i], b = clip[(i + 1) % clip.Count];
            var input = output;
            output = new List<Vector2>();
            Vector2 prev = input[input.Count - 1];
            bool prevIn = Inside(prev, a, b);
            foreach (Vector2 cur in input)
            {
                bool curIn = Inside(cur, a, b);
                if (curIn)
                {
                    if (!prevIn) output.Add(Intersect(prev, cur, a, b));
                    output.Add(cur);
                }
                else if (prevIn) output.Add(Intersect(prev, cur, a, b));
                prev = cur;
                prevIn = curIn;
            }
        }
        return output;
    }

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b)
    {
        return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) >= 0f;
    }

    private static Vector2 Intersect(Vector2 p1, Vector2 p2, Vector2 a, Vector2 b)
    {
        float den = (p1.x - p2.x) * (a.y - b.y) - (p1.y - p2.y) * (a.x - b.x);
        if (Mathf.Abs(den) < 1e-12f) return p2;
        float t = ((p1.x - a.x) * (a.y - b.y) - (p1.y - a.y) * (a.x - b.x)) / den;
        return new Vector2(p1.x + t * (p2.x - p1.x), p1.y + t * (p2.y - p1.y));
    }

    private static List<Vector2> RectPoly(float x0, float y0, float x1, float y1)
    {
        return new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
    }

    private static List<Vector2> FlatToPoly(float[] flat)
    {
        var pts = new List<Vector2>();
        if (flat == null) return pts;
        for (int i = 0; i + 1 < flat.Length; i += 2) pts.Add(new Vector2(flat[i], flat[i + 1]));
        return pts;
    }

    private static float IouMinFor(string cls)
    {
        if (cls == "ground_cover_organic" || cls == "landmark_circle" || cls == "building_open") return IouOrganic;
        if (cls == "bench") return BenchIouMin;
        if (cls == "prop" || cls == "fence_wall" || cls == "tree" || cls == "lamp" || cls == "well") return 0f;
        return IouRect;
    }

    private static Metrics Evaluate(List<Vector2> p, int wl, int hl, string cls)
    {
        var m = new Metrics { iouMin = IouMinFor(cls) };
        float u0 = float.MaxValue, v0 = float.MaxValue, u1 = float.MinValue, v1 = float.MinValue;
        foreach (Vector2 q in p)
        {
            u0 = Mathf.Min(u0, q.x); u1 = Mathf.Max(u1, q.x);
            v0 = Mathf.Min(v0, q.y); v1 = Mathf.Max(v1, q.y);
        }
        m.u0 = u0; m.v0 = v0; m.u1 = u1; m.v1 = v1;
        m.W = u1 - u0; m.D = v1 - v0;
        m.werr = (m.W - wl) / wl;
        m.derr = (m.D - hl) / hl;
        float cu = (u0 + u1) * 0.5f, cv = (v0 + v1) * 0.5f;
        m.center = Mathf.Sqrt((cu - wl * 0.5f) * (cu - wl * 0.5f) + (cv - hl * 0.5f) * (cv - hl * 0.5f));
        m.maxOverflow = Mathf.Max(Mathf.Max(Mathf.Max(0f, -u0), Mathf.Max(0f, u1 - wl)), Mathf.Max(Mathf.Max(0f, -v0), Mathf.Max(0f, v1 - hl)));
        float ai = PolyArea(ClipPoly(p, RectPoly(0f, 0f, wl, hl)));
        float ap = PolyArea(p), al = wl * hl;
        float union = ap + al - ai;
        m.iou = union > 1e-9f ? ai / union : 0f;
        return m;
    }

    // R11.6 真实规则：树/路灯/长椅/水井各自独立标准，不再自动通过
    private static bool Passes(Metrics m, string cls)
    {
        if (cls == "tree")
        {
            float rw = 1f + m.werr, rd = 1f + m.derr;
            return m.maxOverflow <= TolOverflow + Eps && rw >= 0.25f - Eps && rw <= 0.5f + Eps && rd >= 0.25f - Eps && rd <= 0.5f + Eps;
        }
        if (cls == "lamp")
        {
            float rw = 1f + m.werr, rd = 1f + m.derr;
            return m.maxOverflow <= TolOverflow + Eps && rw >= 0.3f - Eps && rw <= 1.0f + Eps && rd >= 0.3f - Eps && rd <= 1.0f + Eps;
        }
        if (cls == "well")
            return m.maxOverflow <= TolOverflow + Eps && m.center <= TolCenter + Eps && 1f + m.werr >= 0.5f - Eps && 1f + m.derr >= 0.5f - Eps;
        if (cls == "bench")
            return m.maxOverflow <= TolOverflow + Eps && m.center <= TolCenter + Eps && m.iou >= BenchIouMin - Eps;
        if (cls == "prop" || cls == "fence_wall")
            return m.maxOverflow <= TolOverflow + Eps;
        return Mathf.Abs(m.werr) <= TolW + Eps && Mathf.Abs(m.derr) <= TolD + Eps
               && m.center <= TolCenter + Eps && m.maxOverflow <= TolOverflow + Eps
               && m.iou >= m.iouMin - Eps;
    }

    private static string ExpectedRule(string cls)
    {
        switch (cls)
        {
            case "building": case "building_courtyard": case "landmark": case "ground_cover_rect": return "strict_rect_iou90";
            case "building_open": return "open_stall_iou75";
            case "ground_cover_organic": case "landmark_circle": return "organic_iou75";
            case "prop": case "fence_wall": return "prop_anchor_overflow15";
            case "bench": return "bench_feet_rule";
            case "tree": return "tree_trunk_rule";
            case "lamp": return "lamp_base_rule";
            case "well": return "well_platform_rule";
            default: return null;
        }
    }

    // ---------------------------------------------------------------- 运行时

    private static List<int> StatesFor(R114Catalog.Item it, BuildingData data)
    {
        var states = new List<int>();
        if (it.kind == "r61")
        {
            R56Storefront tmpl = data.prefab.GetComponent<R56Storefront>();
            R61Decoration dec = data.prefab.GetComponent<R61Decoration>();
            bool swap = tmpl != null && tmpl.r59SwapFootprint;
            bool tile = dec != null && dec.autotile;
            states.Add(0);
            if (swap || tile) states.Add(1);
            return states;
        }
        R56Storefront store = data.prefab.GetComponent<R56Storefront>();
        if (store != null)
        {
            int vc = Mathf.Max(1, store.variantCount);
            for (int v = 0; v < vc; v++)
                for (int o = 0; o < 2; o++) states.Add(o + 2 * v);
            return states;
        }
        states.Add(0);
        if (data.prefab.GetComponent<R55Orientable>() != null) states.Add(1);
        return states;
    }

    private static R114VisualFit.Entry EntryForState(BuildingData data, int state)
    {
        R56Storefront store = data.prefab.GetComponent<R56Storefront>();
        return store != null ? R114VisualFit.TryEntry(data.name, state >> 1) : R114VisualFit.TryEntry(data.name);
    }

    private static bool IsIdentity(R114VisualFit.Entry e, int orient)
    {
        return Mathf.Abs((orient == 1 ? e.scale1 : e.scale) - 1f) < 1e-5f
               && Mathf.Abs(orient == 1 ? e.dx1 : e.dx) < 1e-5f
               && Mathf.Abs(orient == 1 ? e.dy1 : e.dy) < 1e-5f;
    }

    private static GameObject Spawn(BuildingData data, int state)
    {
        return SpawnAt(data, state, grid.GetWorldPosition(0, 0));
    }

    private static GameObject SpawnAt(BuildingData data, int state, Vector3 pos)
    {
        GameObject go = UnityEngine.Object.Instantiate(data.prefab);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.identity;
        R114VisualFit fit = R114VisualFit.Ensure(go, data);
        R56Storefront store = go.GetComponent<R56Storefront>();
        R55Orientable ori = go.GetComponent<R55Orientable>();
        R61Decoration dec = go.GetComponent<R61Decoration>();
        if (store != null) store.SetState(state);
        if (ori != null) ori.SetState(state & 1);
        if (dec != null && store == null) dec.ApplyState(state & 1);
        fit.ApplyNow();
        return go;
    }

    private static Sprite RawSprite(R114VisualFit fit)
    {
        return RawSpriteField != null ? RawSpriteField.GetValue(fit) as Sprite : null;
    }

    private static List<Vector2> RenderedPoly(GameObject go, float[] flat, bool flipX)
    {
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        Sprite s = sr.sprite;
        Vector2 pivot = s.pivot;
        float ppu = s.pixelsPerUnit;
        Vector3 ls = go.transform.lossyScale;
        float sx = Mathf.Abs(ls.x) * (flipX ? -1f : 1f);
        float sy = Mathf.Abs(ls.y);
        Vector3 pos = go.transform.position;
        var pts = new List<Vector2>();
        for (int i = 0; i + 1 < flat.Length; i += 2)
        {
            float u = flat[i], v = flat[i + 1];
            float px = AnchorPxX + (u - v) * CellPx;
            float pyTop = AnchorPxYTop - (u + v) * HalfCellPx;
            float pyBottom = CanvasPx - pyTop;
            float lx = px - pivot.x, ly = pyBottom - pivot.y;
            Vector3 world = pos + new Vector3(lx / ppu * sx, ly / ppu * sy, 0f);
            grid.WorldToCellUnits(world, out float cu, out float cv);
            pts.Add(new Vector2(cu, cv));
        }
        return pts;
    }

    private static Vector3 CellToWorld(float x, float y)
    {
        Vector3 p0 = grid.GetWorldPosition(0, 0);
        Vector3 ax = grid.GetWorldPosition(1, 0) - p0;
        Vector3 ay = grid.GetWorldPosition(0, 1) - p0;
        return p0 + ax * x + ay * y;
    }

    private static void BoxWorldRect(BoxCollider box, Transform t, out float cx, out float cy, out float w, out float h)
    {
        Vector3 ls = t.lossyScale;
        float r = Mathf.Abs(ls.x);
        cx = t.position.x + box.center.x * r;
        cy = t.position.y + box.center.y * Mathf.Abs(ls.y);
        w = box.size.x * r;
        h = box.size.y * Mathf.Abs(ls.y);
    }

    private static void AssertCollider(BuildingData data, GameObject go, R114VisualFit.Entry e, int orient, int state, string label)
    {
        BoxCollider box = go.GetComponent<BoxCollider>();
        Assert.IsNotNull(box, label + " 缺少 BoxCollider");
        BoxCollider tmplBox = data.prefab.GetComponent<BoxCollider>();
        Assert.IsNotNull(tmplBox, label + " prefab 缺少 BoxCollider");
        R56Storefront tmplStore = data.prefab.GetComponent<R56Storefront>();
        bool storeFields = tmplStore != null && (tmplStore.r59Mode || tmplStore.r60Mode || tmplStore.r61Mode);
        Vector3 rawC = storeFields ? (orient == 0 ? tmplStore.colliderCenter0 : tmplStore.colliderCenter1) : tmplBox.center;
        Vector3 rawS = storeFields ? (orient == 0 ? tmplStore.colliderSize0 : tmplStore.colliderSize1) : tmplBox.size;
        float s = orient == 1 ? e.scale1 : e.scale;
        float dx = orient == 1 ? e.dx1 : e.dx;
        float dy = orient == 1 ? e.dy1 : e.dy;
        float r = Mathf.Abs(go.transform.lossyScale.x);
        Assert.Greater(r, 0f, label + " 根缩放");

        Assert.AreEqual(s * rawS.x, box.size.x, 0.02f, label + " 碰撞盒宽未随视觉同比例缩放");
        Assert.AreEqual(s * rawS.y, box.size.y, 0.02f, label + " 碰撞盒高未随视觉同比例缩放");
        Assert.AreEqual(0.2f, box.size.z, 0.001f, label + " 碰撞盒厚度");
        Assert.Greater(box.size.x, 0.05f, label + " 碰撞盒宽度过小");
        Assert.Greater(box.size.y, 0.05f, label + " 碰撞盒高度过小");
        float cwX = box.center.x * r;
        float cwY = box.center.y * r;
        Assert.AreEqual(s * rawC.x * r + dx, cwX, 0.005f, label + " 碰撞盒中心 X 未跟随视觉偏移");
        Assert.AreEqual(s * rawC.y * r + dy, cwY, 0.005f, label + " 碰撞盒中心 Y 未跟随视觉偏移");
        Assert.IsTrue(box.enabled, label + " 碰撞盒未启用");
    }

    private class Totals
    {
        public int passStates, unresolvedStates, designStates, redStates, placeholderStates, clickChecked, states;
    }

    private static void AssertOneState(R114Catalog.Item it, BuildingData data, R114VisualFit.Entry e, int state, Totals t)
    {
        string label = R114Catalog.DisplayId(it) + (it.isTrue ? "[True]" : "") + "_s" + state;
        int orient = state & 1;
        GameObject go = null;
        try
        {
            go = Spawn(data, state);
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr, label + " 根节点缺少 SpriteRenderer");
            Assert.IsNotNull(sr.sprite, label + " 精灵为空");
            R114VisualFit fit = go.GetComponent<R114VisualFit>();
            Vector2Int fp = R56Storefront.Footprint(data, state);
            int ew = orient == 0 ? e.logicalW : e.logicalW1;
            int eh = orient == 0 ? e.logicalH : e.logicalH1;
            Assert.AreEqual(ew, fp.x, label + " 占地宽");
            Assert.AreEqual(eh, fp.y, label + " 占地高");
            AssertCollider(data, go, e, orient, state, label);

            Sprite raw = RawSprite(fit);
            Assert.IsNotNull(raw, label + " 原画精灵为空");
            // 占位菱形必须已全部消除
            Assert.IsFalse(e.cls == "placeholder" || e.status == "missing_art", label + " 正式目录仍为占位资源");
            Assert.IsFalse(data.prefab.name.ToLowerInvariant().Contains("placeholder"), label + " 使用了占位 prefab " + data.prefab.name);
            Assert.IsFalse(raw.name.ToLowerInvariant().Contains("placeholder"), label + " 精灵仍为占位图 " + raw.name);

            Assert.AreEqual(AnchorPxX, raw.pivot.x, 1f, label + " 原画 pivot X 不在 (600,1150)");
            Assert.AreEqual(CanvasPx - AnchorPxYTop, raw.pivot.y, 1f, label + " 原画 pivot Y 不在 (600,1150)");
            Assert.AreEqual(100f, raw.pixelsPerUnit, 0.01f, label + " 原画 PPU 非 100");
            Assert.IsTrue(raw.texture != null && raw.texture.width == raw.texture.height && raw.texture.width >= 256, label + " 原画贴图非正方形或过小");
            if (e.origin == "R116_new")
            {
                Assert.AreEqual(1200, raw.texture.width, label + " 新美术贴图宽度应为 1200");
                Assert.AreEqual(1200, raw.texture.height, label + " 新美术贴图高度应为 1200");
            }
            float rootScale = data.prefab.transform.localScale.x;
            Assert.AreEqual(0.2f, rootScale, 0.001f, label + " prefab 根缩放非 0.2");

            float s = orient == 1 ? e.scale1 : e.scale;
            float dx = orient == 1 ? e.dx1 : e.dx;
            float dy = orient == 1 ? e.dy1 : e.dy;
            bool identity = IsIdentity(e, orient);
            if (!identity)
            {
                Assert.AreNotSame(raw, sr.sprite, label + " 非恒等配置未重建精灵");
                Vector2 shift = new Vector2((raw.pivot.x - sr.sprite.pivot.x) / sr.sprite.pixelsPerUnit * rootScale,
                                            (raw.pivot.y - sr.sprite.pivot.y) / sr.sprite.pixelsPerUnit * rootScale);
                Assert.AreEqual(dx, shift.x, 0.004f, label + " 锚点 X 偏移");
                Assert.AreEqual(dy, shift.y, 0.004f, label + " 锚点 Y 偏移");
            }
            else
            {
                Assert.AreSame(raw, sr.sprite, label + " 恒等配置不应重建精灵");
            }

            List<Vector2> poly = RenderedPoly(go, R114VisualFit.GroundPoly(e, orient), sr.flipX);
            Metrics m = Evaluate(poly, fp.x, fp.y, e.cls);
            float f = orient == 1 ? 1f : 0f;
            float eW = Mathf.Lerp(e.werr, e.werr1, f);
            float eD = Mathf.Lerp(e.derr, e.derr1, f);
            float eC = Mathf.Lerp(e.centerErr, e.centerErr1, f);
            float eO = Mathf.Lerp(e.overflow, e.overflow1, f);
            float eI = Mathf.Lerp(e.iou, e.iou1, f);
            Assert.AreEqual(eW, m.werr, 0.006f, label + " 运行时宽度误差与配置不符");
            Assert.AreEqual(eD, m.derr, 0.006f, label + " 运行时深度误差与配置不符");
            Assert.AreEqual(eC, m.center, 0.006f, label + " 运行时中心偏移与配置不符");
            Assert.AreEqual(eO, m.maxOverflow, 0.006f, label + " 运行时越界与配置不符");
            Assert.AreEqual(eI, m.iou, 0.03f, label + " 运行时 IoU 与配置不符");

            bool pass = Passes(m, e.cls);
            string detail = string.Format(" w={0:0.00} d={1:0.00} werr={2:0.0%} derr={3:0.0%} center={4:0.000} ov={5:0.000} iou={6:0.000} min={7:0.00} [{8}/{9}]",
                m.W, m.D, m.werr, m.derr, m.center, m.maxOverflow, m.iou, m.iouMin, e.status, e.rule);
            if (e.status == "needs_redraw")
            {
                Assert.IsFalse(pass, label + " 标需要重绘的条目不应通过规则" + detail);
                Assert.IsTrue(identity, label + " needs_redraw 运行时参数必须为恒等（参考拟合仅作诊断）");
                t.unresolvedStates++;
                t.redStates++;
            }
            else if (e.status == "needs_design_decision")
            {
                Assert.IsTrue(pass, label + " 空白底板条目几何应先通过规则" + detail);
                Assert.IsTrue(identity, label + " 待设计决定条目运行时参数应为恒等");
                Assert.IsTrue((e.note ?? "").Contains("待调查"), label + " needs_design_decision 缺少待调查说明");
                t.unresolvedStates++;
                t.designStates++;
            }
            else
            {
                Assert.IsTrue(e.status == "passed" || e.status == "fixed_and_passed", label + " 非法状态 " + e.status);
                Assert.IsTrue(pass, label + " 未通过占地规则" + detail);
                t.passStates++;
                if (e.status == "passed")
                {
                    Assert.IsTrue(identity, label + " passed 应为恒等缩放/零偏移");
                }
                else
                {
                    Assert.IsFalse(identity, label + " fixed_and_passed 应存在实际拟合修复");
                }
            }
            Assert.IsTrue(!string.IsNullOrEmpty(e.rule), label + " 缺少规则标签");
            Assert.AreEqual(ExpectedRule(e.cls), e.rule, label + " 规则标签与类别不符");

            // 点击区域必须覆盖建筑接地中心
            BoxCollider box = go.GetComponent<BoxCollider>();
            Vector3 gcWorld = CellToWorld(fp.x * 0.5f, fp.y * 0.5f);
            float bx, by, bw, bh;
            BoxWorldRect(box, go.transform, out bx, out by, out bw, out bh);
            Assert.IsTrue(gcWorld.x >= bx - bw * 0.5f - 0.005f && gcWorld.x <= bx + bw * 0.5f + 0.005f
                       && gcWorld.y >= by - bh * 0.5f - 0.005f && gcWorld.y <= by + bh * 0.5f + 0.005f, label + " 碰撞盒未覆盖接地中心");
            t.clickChecked++;
        }
        finally
        {
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
        }
    }

    // ---------------------------------------------------------------- 测试

    [Test]
    public void EveryFormalCatalogState_RuntimeTransformMeetsGroundRule()
    {
        Assert.IsFalse(R114VisualFit.FitDisabled, "测试必须开启视觉对齐");
        List<R114VisualFit.Entry> entries = R114VisualFit.AllEntries();
        Assert.Greater(entries.Count, 0, "视觉配置为空");
        var allowed = new HashSet<string> { "passed", "fixed_and_passed", "needs_redraw", "needs_design_decision", "missing_art", "uncertain", "inactive_legacy" };
        var cfgStatus = new Dictionary<string, string>();
        foreach (R114VisualFit.Entry e in entries)
        {
            cfgStatus[e.id] = e.status;
            Assert.IsTrue(allowed.Contains(e.status), e.id + " 非法状态 " + e.status);
            Assert.IsTrue(e.origin == "R116_new" || e.origin == "R115_retained", e.id + " 缺少 origin 标记");
        }

        List<R114Catalog.Item> items = R114Catalog.All();
        int normal = 0, trueItems = 0;
        foreach (R114Catalog.Item it in items)
        {
            if (it.isTrue) trueItems++; else normal++;
            Assert.IsTrue(cfgStatus.ContainsKey(it.id), it.id + " 目录条目无视觉配置");
        }
        Assert.AreEqual(cfgStatus.Count, normal, "普通目录条目数应等于配置条目数");
        Assert.Greater(trueItems, 0, "应动态枚举到 NG+ 真版本");

        var t = new Totals();
        int expectedStates = 0;
        foreach (R114Catalog.Item it in items)
        {
            BuildingData data = R114Catalog.DataFor(it);
            Assert.IsNotNull(data, it.id + " BuildingData 缺失");
            Assert.IsNotNull(data.prefab, it.id + " prefab 缺失");
            R114VisualFit.Entry baseEntry = R114VisualFit.TryEntry(data.name);
            Assert.IsNotNull(baseEntry, data.name + " 缺少视觉配置");
            R56Storefront storeForState = data.prefab.GetComponent<R56Storefront>();
            List<int> states = StatesFor(it, data);
            Assert.Greater(states.Count, 0, it.id + " 没有可枚举状态");
            expectedStates += states.Count;
            foreach (int state in states)
            {
                R114VisualFit.Entry e = storeForState != null
                    ? R114VisualFit.TryEntry(data.name, state >> 1)
                    : baseEntry;
                Assert.IsNotNull(e, data.name + " 状态" + state + " 缺少视觉配置");
                AssertOneState(it, data, e, state, t);
                t.states++;
            }
        }
        Assert.AreEqual(expectedStates, t.states, "动态枚举状态数");
        Assert.Greater(t.passStates, 0, "应有通过状态");
        Assert.AreEqual(t.states, t.passStates + t.unresolvedStates, "通过 + 未解决应覆盖全部状态");
        Assert.AreEqual(t.designStates, t.unresolvedStates, "未解决状态应仅为待设计决定（无 needs_redraw/占位）");
        Assert.AreEqual(t.states, t.clickChecked, "点击检查应覆盖全部状态");
        Assert.AreEqual(0, t.redStates, "R11.6 不应再有 needs_redraw 条目");
        Assert.AreEqual(0, t.placeholderStates, "正式目录不应再有占位");
    }

    [Test]
    public void RuntimeConfig_EnforcesUpscaleIdentityAndRealRules()
    {
        List<R114VisualFit.Entry> entries = R114VisualFit.AllEntries();
        int checkedEntries = 0;
        foreach (R114VisualFit.Entry e in entries)
        {
            Assert.IsNotNull(ExpectedRule(e.cls), e.id + " 未知类别 " + e.cls);
            Assert.AreEqual(ExpectedRule(e.cls), e.rule, e.id + " rule 与 cls 不符");
            for (int o = 0; o < 2; o++)
            {
                float s = o == 1 ? e.scale1 : e.scale;
                Assert.LessOrEqual(s, MaxUpscale + 1e-4f, e.id + " 朝向" + o + " 缩放超过 4/3 上限: " + s);
                Assert.Greater(s, 0f, e.id + " 缩放非正");
            }
            Assert.AreEqual(e.status == "needs_redraw", e.needsRedraw, e.id + " needsRedraw 与 status 不一致");
            if (e.status == "passed") Assert.IsTrue(IsIdentity(e, 0) && IsIdentity(e, 1), e.id + " passed 必须恒等");
            if (e.status == "fixed_and_passed") Assert.IsFalse(IsIdentity(e, 0) && IsIdentity(e, 1), e.id + " fixed_and_passed 缺少拟合");
            if (e.status != "passed" && e.status != "fixed_and_passed") Assert.IsTrue(IsIdentity(e, 0) && IsIdentity(e, 1), e.id + " 非通过状态运行时必须恒等");
            Assert.IsTrue(e.occlusion == 0 || e.occlusion == 1, e.id + " occlusion 非 0/1");
            Assert.IsFalse(string.IsNullOrEmpty(e.basis), e.id + " 缺少标注依据 basis");
            Assert.IsTrue(e.confidence == "high" || e.confidence == "medium" || e.confidence == "low" || e.confidence == "n/a", e.id + " confidence 非法: " + e.confidence);
            Assert.IsTrue(e.groundPoly0 != null && e.groundPoly0.Length >= 6, e.id + " groundPoly0 顶点不足");
            Assert.IsTrue(e.groundPoly1 != null && e.groundPoly1.Length >= 6, e.id + " groundPoly1 顶点不足");
            List<Vector2> p0 = FlatToPoly(e.groundPoly0);
            float u0 = float.MaxValue, v0 = float.MaxValue, u1 = float.MinValue, v1 = float.MinValue;
            foreach (Vector2 q in p0) { u0 = Mathf.Min(u0, q.x); u1 = Mathf.Max(u1, q.x); v0 = Mathf.Min(v0, q.y); v1 = Mathf.Max(v1, q.y); }
            Assert.AreEqual(u1 - u0, e.groundW, 0.01f, e.id + " groundW 与轮廓不符");
            Assert.AreEqual(v1 - v0, e.groundD, 0.01f, e.id + " groundD 与轮廓不符");
            Assert.AreEqual((u0 + u1) * 0.5f, e.groundCenterU, 0.01f, e.id + " groundCenterU 与轮廓不符");
            Assert.AreEqual((v0 + v1) * 0.5f, e.groundCenterV, 0.01f, e.id + " groundCenterV 与轮廓不符");
            if (e.status == "needs_design_decision") Assert.IsTrue((e.note ?? "").Contains("待调查"), e.id + " 待调查说明缺失");
            checkedEntries++;
        }
        Assert.AreEqual(entries.Count, checkedEntries, "配置条目应全部检查");

        // 树 / 路灯 / 长椅 / 水井规则不得自动通过
        Assert.IsTrue(Passes(Evaluate(RectPoly(0, 0, 0.84f, 0.84f), 2, 2, "tree"), "tree"), "树干圆 0.84 在 2×2 内应通过树规则");
        Assert.IsFalse(Passes(Evaluate(RectPoly(0, 0, 2f, 2f), 2, 2, "tree"), "tree"), "树规则不得放行满格树干");
        Assert.IsFalse(Passes(Evaluate(RectPoly(-0.6f, 0, 0.2f, 0.8f), 2, 2, "tree"), "tree"), "树规则不得放行越界树干");
        Assert.IsTrue(Passes(Evaluate(RectPoly(0, 0, 0.58f, 0.58f), 1, 1, "lamp"), "lamp"), "灯座 0.58 应通过路灯规则");
        Assert.IsFalse(Passes(Evaluate(RectPoly(-0.2f, 0, 0.38f, 0.58f), 1, 1, "lamp"), "lamp"), "路灯越界 0.2 不得通过");
        Assert.IsFalse(Passes(Evaluate(RectPoly(0, 0, 1.2f, 1.2f), 1, 1, "lamp"), "lamp"), "路灯底座过大不得通过");
        Assert.IsTrue(Passes(Evaluate(RectPoly(0, 0, 2f, 1f), 2, 1, "bench"), "bench"), "满占地长椅应通过长椅规则");
        Assert.IsFalse(Passes(Evaluate(RectPoly(0, 0, 0.5f, 0.25f), 2, 1, "bench"), "bench"), "长椅底座过小不得通过");
        Assert.IsFalse(Passes(Evaluate(RectPoly(-0.2f, 0, 1f, 1f), 2, 1, "bench"), "bench"), "长椅越界不得通过");
        Assert.IsTrue(Passes(Evaluate(RectPoly(0.25f, 0.28f, 1.75f, 1.72f), 2, 2, "well"), "well"), "井台 1.5×1.44 应通过水井规则");
        Assert.IsFalse(Passes(Evaluate(RectPoly(0, 0, 0.5f, 0.5f), 2, 2, "well"), "well"), "井台过小不得通过");
        Assert.IsFalse(Passes(Evaluate(RectPoly(-0.2f, 0, 1.5f, 1.5f), 2, 2, "well"), "well"), "井台越界不得通过");
    }

    [Test]
    public void NewArtReferences_UiAndPrefabs_Complete()
    {
        TextAsset ta = Resources.Load<TextAsset>("EconomyR3/watercolor_building_map");
        Assert.IsNotNull(ta, "缺少 watercolor_building_map");
        WatercolorMapConfig map = JsonUtility.FromJson<WatercolorMapConfig>(ta.text);
        Assert.IsNotNull(map);
        List<R114VisualFit.Entry> entries = R114VisualFit.AllEntries();
        var byId = new Dictionary<string, R114VisualFit.Entry>();
        foreach (R114VisualFit.Entry e in entries) byId[e.id] = e;
        var newIds = new HashSet<string>();
        foreach (R114VisualFit.Entry e in entries) if (e.origin == "R116_new") newIds.Add(e.id);
        Assert.Greater(newIds.Count, 0, "未找到 R116 新美术条目");
        int r116Map = 0;
        foreach (WatercolorMapEntry m in map.entries)
        {
            if (string.IsNullOrEmpty(m.id)) continue;
            if (!string.IsNullOrEmpty(m.icon))
                Assert.IsNotNull(Resources.Load<Sprite>(m.icon), m.id + " 目录图标缺失 " + m.icon);
            if (m.source != "R116") continue;
            r116Map++;
            Assert.IsTrue(newIds.Contains(m.id), m.id + " map R116 条目未标记为新美术");
            Assert.IsFalse(string.IsNullOrEmpty(m.prefab), m.id + " prefab 路径为空");
            GameObject prefab = Resources.Load<GameObject>(m.prefab);
            Assert.IsNotNull(prefab, m.id + " prefab 加载失败 " + m.prefab);
            Assert.IsTrue(m.prefab.StartsWith("R116/Prefabs/"), m.id + " 应使用独立新 prefab 目录: " + m.prefab);
            Assert.IsFalse(prefab.name.ToLowerInvariant().Contains("placeholder"), m.id + " 仍引用共享占位 prefab: " + prefab.name);
            Assert.AreEqual(m.id, prefab.name, m.id + " 独立 prefab 命名不符");
            BuildingData bd = R114Catalog.BaseData(m.id);
            Assert.IsNotNull(bd, m.id + " BuildingData 缺失");
            Assert.AreEqual(prefab, bd.prefab, m.id + " BuildingData 未引用新 prefab");
            Assert.AreEqual(m.visualWidth, bd.width, m.id + " 逻辑宽/视觉宽不一致");
            Assert.AreEqual(m.visualHeight, bd.height, m.id + " 逻辑深/视觉深不一致");
            R114VisualFit.Entry e = byId[m.id];
            bool refit = e.status == "fixed_and_passed" && (e.basis ?? "").StartsWith("R11.7.1", StringComparison.Ordinal);
            if (refit)
            {
                // R11.7.1 返修稿：允许等比缩放贴合占地 + 锚点平移，但必须实际通过规则且零越界
                List<Vector2> rawPoly = FlatToPoly(e.groundPoly0);
                float fdu = 3.5355339f * e.dx + 7.0710678f * e.dy;
                float fdv = -3.5355339f * e.dx + 7.0710678f * e.dy;
                Metrics rm = Evaluate(TransformPoly(rawPoly, e.scale, fdu, fdv), e.logicalW, e.logicalH, e.cls);
                Assert.IsTrue(Passes(rm, e.cls), m.id + " R11.7.1 拟合未通过占地规则");
                Assert.LessOrEqual(e.scale, MaxUpscale + 1e-4f, m.id + " R11.7.1 拟合超放大上限");
                Assert.LessOrEqual(rm.maxOverflow, 0.004f, m.id + " R11.7.1 拟合越出逻辑占地");
            }
            else
            {
                Assert.IsTrue(IsIdentity(e, 0), m.id + " 新美术应为恒等运行时参数");
                Assert.IsTrue(e.status == "passed" || e.status == "needs_design_decision", m.id + " 新美术状态异常 " + e.status);
            }
            SpriteRenderer sr = prefab.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr != null ? sr.sprite : null, m.id + " prefab 缺少 Sprite");
            Assert.AreEqual(1200, sr.sprite.texture.width, m.id + " 新 prefab 贴图尺寸");
            Sprite icon = Resources.Load<Sprite>(m.icon);
            Assert.IsNotNull(icon, m.id + " map 图标缺失");
        }
        Assert.Greater(r116Map, 0, "map 中应存在 R116 来源条目");
        foreach (string id in newIds)
        {
            if (id.StartsWith("r59_") || id.StartsWith("r60_"))
                Assert.IsNotNull(Resources.Load<Sprite>("TownIcons/" + id), id + " 缺少 TownIcons 图标");
            BuildingData bd = R114Catalog.BaseData(id);
            if (bd != null && bd.prefab != null)
            {
                SpriteRenderer sr = bd.prefab.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(sr != null ? sr.sprite : null, id + " prefab 精灵为空");
            }
        }
        // apartment_True：复用新外观 + 真建筑标记
        R114Catalog.Item aptTrue = null, aptBase = null;
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (it.id != "apartment") continue;
            if (it.isTrue) aptTrue = it; else aptBase = it;
        }
        Assert.IsNotNull(aptBase, "目录缺少 apartment");
        Assert.IsNotNull(aptTrue, "目录缺少 apartment_True");
        BuildingData tb = R114Catalog.DataFor(aptTrue);
        BuildingData bb = R114Catalog.DataFor(aptBase);
        Assert.IsTrue(tb.isTrueVersion, "apartment_True 未设置 isTrueVersion");
        Assert.AreEqual(bb.prefab, tb.prefab, "apartment_True 应复用普通新外观 prefab");
        Assert.AreEqual("apartment", tb.prefab.name, "apartment_True prefab 错误: " + tb.prefab.name);
        Assert.IsTrue(tb.prefab.name.ToLowerInvariant().IndexOf("placeholder") < 0, "apartment_True 仍为占位 prefab");
        Assert.IsTrue(IsIdentity(byId["apartment"], 0), "apartment 应为恒等运行时参数");

        // 全部正式目录不应再有占位 prefab / 占位精灵
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            BuildingData d = R114Catalog.DataFor(it);
            Assert.IsFalse(d.prefab.name.ToLowerInvariant().Contains("placeholder"), it.id + " 仍引用占位 prefab");
            Assert.IsFalse(d.prefab.transform.name.ToLowerInvariant().Contains("placeholder"), it.id + " prefab 根节点仍为占位名");
            SpriteRenderer sr = d.prefab.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
                Assert.IsFalse(sr.sprite.name.ToLowerInvariant().Contains("placeholder"), it.id + " 精灵仍为占位");
        }
    }

    [Test]
    public void OldWidthOnlyRule_RejectsKnownCounterexamples()
    {
        // 4×4 等比放大 1.25 → 5×5，但逻辑占地 4×6：横向宽度看似匹配，两方向均超差
        Metrics a = Evaluate(RectPoly(0, 0, 5, 5), 4, 6, "building");
        Assert.Greater(Mathf.Abs(a.werr), TolW, "5×5 vs 4×6 宽度应超差");
        Assert.Greater(Mathf.Abs(a.derr), TolD, "5×5 vs 4×6 深度应超差");
        Assert.Less(a.iou, IouRect, "5×5 vs 4×6 IoU 应不足");
        Assert.IsFalse(Passes(a, "building"), "旧宽度法不得通过 5×5 vs 4×6");
        // 6×4 错配 6×6：原样 6×4 深度不足；等比 1.5 → 9×6 宽度超差
        Assert.IsFalse(Passes(Evaluate(RectPoly(0, 0, 6, 4), 6, 6, "building"), "building"));
        Assert.IsFalse(Passes(Evaluate(RectPoly(0, 0, 9, 6), 6, 6, "building"), "building"));
        // 越界：4.3×6 对 4×6
        Metrics ov = Evaluate(RectPoly(0, 0, 4.3f, 6), 4, 6, "building");
        Assert.Greater(ov.maxOverflow, TolOverflow, "4.3×6 越界应超过 0.15");
        Assert.IsFalse(Passes(ov, "building"));

        // R11.4 旧配置拟合：在 R11.6 规则下被拒绝的条目全部动态枚举
        string oldPath = "Assets/Resources/R114/visual_fit.json";
        Assert.IsTrue(File.Exists(oldPath), "缺少 R11.4 旧配置对照文件");
        var oldCfg = JsonUtility.FromJson<R114VisualFit.Config>(File.ReadAllText(oldPath));
        Assert.IsNotNull(oldCfg);
        var curById = new Dictionary<string, R114VisualFit.Entry>();
        foreach (R114VisualFit.Entry e in R114VisualFit.AllEntries()) curById[e.id] = e;
        int oldRejected = 0, oldChecked = 0;
        foreach (R114VisualFit.Entry old in oldCfg.entries)
        {
            R114VisualFit.Entry cur;
            if (old == null || old.cls == "placeholder" || !curById.TryGetValue(old.id, out cur) || cur.cls == "placeholder") continue;
            List<Vector2> raw = FlatToPoly(cur.groundPoly0);
            if (raw.Count < 3) continue;
            float du = 3.5355339f * old.dx + 7.0710678f * old.dy;
            float dv = -3.5355339f * old.dx + 7.0710678f * old.dy;
            Metrics om = Evaluate(TransformPoly(raw, old.scale, du, dv), cur.logicalW, cur.logicalH, cur.cls);
            oldChecked++;
            if (!Passes(om, cur.cls))
            {
                oldRejected++;
                Metrics cm = Evaluate(TransformPoly(raw, cur.scale, 3.5355339f * cur.dx + 7.0710678f * cur.dy, -3.5355339f * cur.dx + 7.0710678f * cur.dy), cur.logicalW, cur.logicalH, cur.cls);
                Assert.IsTrue(Passes(cm, cur.cls), cur.id + " 当前配置仍未通过规则");
                Assert.IsTrue(cur.status == "passed" || cur.status == "fixed_and_passed" || cur.status == "needs_design_decision", cur.id + " 被拒旧配置对应状态异常: " + cur.status);
            }
        }
        Assert.Greater(oldChecked, 0, "应枚举到 R11.4 旧配置条目");
        Assert.Greater(oldRejected, 0, "R11.4 旧配置应至少有一条被 R11.6 规则拒绝");
    }

    private static List<Vector2> TransformPoly(List<Vector2> p, float s, float du, float dv)
    {
        var o = new List<Vector2>(p.Count);
        foreach (Vector2 q in p) o.Add(new Vector2(q.x * s + du, q.y * s + dv));
        return o;
    }

    [Test]
    public void OrientationAndSwap_CoordinateTransformsConsistent()
    {
        int checkedOrient = 0, checkedSwap = 0, expectedOrient = 0, expectedSwap = 0;
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (it.isTrue) continue;
            BuildingData data = R114Catalog.DataFor(it);
            List<int> states = StatesFor(it, data);
            if (!states.Contains(1)) continue;
            R114VisualFit.Entry e0 = EntryForState(data, 0);
            expectedOrient++;
            Vector2Int f0 = R56Storefront.Footprint(data, 0);
            Vector2Int f1 = R56Storefront.Footprint(data, 1);
            bool fpSwapped = f1 != f0 && f1 == new Vector2Int(data.height, data.width);
            if (fpSwapped) expectedSwap++;
            int state1 = states.Find(s => (s & 1) == 1);
            R114VisualFit.Entry e = EntryForState(data, state1);
            GameObject g0 = null, g1 = null;
            try
            {
                g0 = Spawn(data, 0);
                g1 = Spawn(data, state1);
                SpriteRenderer sr0 = g0.GetComponent<SpriteRenderer>();
                SpriteRenderer sr1 = g1.GetComponent<SpriteRenderer>();
                Assert.AreEqual(f0.x, e0.logicalW, it.id + " o0 逻辑宽");
                Assert.AreEqual(f0.y, e0.logicalH, it.id + " o0 逻辑深");
                Assert.AreEqual(f1.x, e.logicalW1, it.id + " o1 逻辑宽");
                Assert.AreEqual(f1.y, e.logicalH1, it.id + " o1 逻辑深");
                List<Vector2> p0 = RenderedPoly(g0, R114VisualFit.GroundPoly(e0, 0), sr0.flipX);
                List<Vector2> p1 = RenderedPoly(g1, R114VisualFit.GroundPoly(e, 1), sr1.flipX);
                Assert.IsTrue(p0.Count >= 3 && p1.Count >= 3, it.id + " 轮廓顶点不足");

                bool hasStore = data.prefab.GetComponent<R56Storefront>() != null;
                bool hasOri = data.prefab.GetComponent<R55Orientable>() != null;
                if (fpSwapped)
                {
                    Assert.AreEqual(new Vector2Int(data.height, data.width), f1, it.id + " 切轴朝向应交换宽高");
                    checkedSwap++;
                }
                else
                {
                    Assert.AreEqual(new Vector2Int(data.width, data.height), f1, it.id + " 非切轴朝向不得交换宽高");
                }
                // 避免二次镜像：只有 R55Orientable（无 R56Storefront）使用 flipX；贴图自带 o1 的不得 flip
                if (hasOri && !hasStore) Assert.IsTrue(sr1.flipX, it.id + " R55Orientable 朝向1 应 flipX");
                else Assert.IsFalse(sr1.flipX, it.id + " 朝向1 不得二次镜像");
                if (hasStore && !hasOri) Assert.IsFalse(sr1.flipX, it.id + " 商铺贴图朝向1 不得 flipX");

                Metrics m1 = Evaluate(p1, f1.x, f1.y, e.cls);
                Assert.IsTrue(Passes(m1, e.cls), it.id + " 朝向1 轮廓未通过规则: werr=" + m1.werr + " derr=" + m1.derr + " ov=" + m1.maxOverflow + " iou=" + m1.iou);
                Assert.IsTrue(m1.maxOverflow <= TolOverflow + Eps, it.id + " 朝向1 轮廓越界");
                checkedOrient++;
            }
            finally
            {
                if (g0 != null) UnityEngine.Object.DestroyImmediate(g0);
                if (g1 != null) UnityEngine.Object.DestroyImmediate(g1);
            }
        }
        Assert.Greater(expectedOrient, 0, "应动态枚举到双朝向建筑");
        Assert.AreEqual(expectedOrient, checkedOrient, "双朝向检查应覆盖全部可朝向条目");
        Assert.Greater(expectedSwap, 0, "应存在切轴朝向条目");
        Assert.AreEqual(expectedSwap, checkedSwap, "切轴检查应覆盖全部切轴条目");
    }

    [Test]
    public void MoveAndRotate_KeepRenderedGroundConsistent()
    {
        int checkedMove = 0, checkedRotate = 0, expectedMove = 0, expectedRotate = 0;
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (it.isTrue) continue;
            BuildingData data = R114Catalog.DataFor(it);
            List<int> states = StatesFor(it, data);
            R114VisualFit.Entry e0 = EntryForState(data, 0);
            int state1 = states.Contains(1) ? states.Find(s => (s & 1) == 1) : 0;
            R114VisualFit.Entry e1 = EntryForState(data, state1);
            expectedMove++;
            if (state1 != 0) expectedRotate++;
            GameObject a = null, b = null;
            try
            {
                a = Spawn(data, 0);
                b = SpawnAt(data, 0, grid.GetWorldPosition(17, 23));
                List<Vector2> pa = RenderedPoly(a, R114VisualFit.GroundPoly(e0, 0), a.GetComponent<SpriteRenderer>().flipX);
                List<Vector2> pb = RenderedPoly(b, R114VisualFit.GroundPoly(e0, 0), b.GetComponent<SpriteRenderer>().flipX);
                Assert.AreEqual(pa.Count, pb.Count, it.id + " 移动后顶点数");
                for (int i = 0; i < pa.Count; i++)
                {
                    Assert.AreEqual(17f, pb[i].x - pa[i].x, 0.002f, it.id + " 移动后占地 X 不一致");
                    Assert.AreEqual(23f, pb[i].y - pa[i].y, 0.002f, it.id + " 移动后占地 Y 不一致");
                }
                checkedMove++;

                if (state1 != 0)
                {
                    List<Vector2> p0 = RenderedPoly(a, R114VisualFit.GroundPoly(e0, 0), a.GetComponent<SpriteRenderer>().flipX);
                    R56Storefront store = a.GetComponent<R56Storefront>();
                    R55Orientable ori = a.GetComponent<R55Orientable>();
                    R114VisualFit fit = a.GetComponent<R114VisualFit>();
                    if (store != null) store.SetState(state1);
                    if (ori != null) ori.SetState(1);
                    fit.ApplyNow();
                    List<Vector2> p1 = RenderedPoly(a, R114VisualFit.GroundPoly(e1, 1), a.GetComponent<SpriteRenderer>().flipX);
                    GameObject fresh = null;
                    try
                    {
                        fresh = Spawn(data, state1);
                        List<Vector2> pf = RenderedPoly(fresh, R114VisualFit.GroundPoly(e1, 1), fresh.GetComponent<SpriteRenderer>().flipX);
                        Assert.AreEqual(pf.Count, p1.Count, it.id + " 旋转后顶点数");
                        for (int i = 0; i < pf.Count; i++)
                            Assert.AreEqual(0f, Vector2.Distance(pf[i], p1[i]), 0.002f, it.id + " 旋转后占地与新建不一致");
                    }
                    finally { if (fresh != null) UnityEngine.Object.DestroyImmediate(fresh); }
                    if (store != null) store.SetState(0);
                    if (ori != null) ori.SetState(0);
                    fit.ApplyNow();
                    List<Vector2> back = RenderedPoly(a, R114VisualFit.GroundPoly(e0, 0), a.GetComponent<SpriteRenderer>().flipX);
                    for (int i = 0; i < p0.Count; i++)
                        Assert.AreEqual(0f, Vector2.Distance(p0[i], back[i]), 0.002f, it.id + " 旋转还原后占地不一致");
                    checkedRotate++;
                }
            }
            finally
            {
                if (a != null) UnityEngine.Object.DestroyImmediate(a);
                if (b != null) UnityEngine.Object.DestroyImmediate(b);
            }
        }
        Assert.AreEqual(expectedMove, checkedMove, "移动检查应覆盖全部普通条目");
        Assert.AreEqual(expectedRotate, checkedRotate, "旋转检查应覆盖全部可朝向条目");
        Assert.Greater(checkedRotate, 0, "应存在可旋转条目");
    }

    [Test]
    public void PreviewAndPlaced_FullVisualTransformMatch()
    {
        int checkedCount = 0, expected = 0;
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (it.isTrue) continue;
            BuildingData data = R114Catalog.DataFor(it);
            foreach (int state in StatesFor(it, data))
            {
                expected++;
                R114VisualFit.Entry e = EntryForState(data, state);
                int orient = state & 1;
                GameObject preview = null, placed = null;
                try
                {
                    Vector3 pos = grid.GetWorldPosition(3, 5);
                    preview = UnityEngine.Object.Instantiate(data.prefab, pos, Quaternion.identity);
                    R56Storefront pStore = preview.GetComponent<R56Storefront>();
                    R55Orientable pOri = preview.GetComponent<R55Orientable>();
                    if (pStore != null) pStore.SetState(state);
                    if (pOri != null) pOri.SetState(orient);
                    foreach (Collider c in preview.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    foreach (SpriteRenderer s in preview.GetComponentsInChildren<SpriteRenderer>(true)) s.sortingOrder = 60000;
                    R114VisualFit pFit = R114VisualFit.Ensure(preview, data);
                    pFit.ApplyNow();

                    placed = UnityEngine.Object.Instantiate(data.prefab, pos, Quaternion.identity);
                    R114VisualFit bFit = R114VisualFit.Ensure(placed, data);
                    R56Storefront bStore = placed.GetComponent<R56Storefront>();
                    R55Orientable bOri = placed.GetComponent<R55Orientable>();
                    if (bStore != null) bStore.SetState(state);
                    if (bOri != null) bOri.SetState(orient);
                    bFit.ApplyNow();

                    SpriteRenderer psr = preview.GetComponent<SpriteRenderer>();
                    SpriteRenderer bsr = placed.GetComponent<SpriteRenderer>();
                    Assert.AreEqual(bsr.sprite.name, psr.sprite.name, it.id + " 预览/落成精灵名不一致");
                    Assert.AreEqual(bsr.sprite.pixelsPerUnit, psr.sprite.pixelsPerUnit, 1e-4f, it.id + " 预览/落成 PPU 不一致");
                    Assert.AreEqual(bsr.sprite.pivot.x, psr.sprite.pivot.x, 0.01f, it.id + " 预览/落成 pivot X 不一致");
                    Assert.AreEqual(bsr.sprite.pivot.y, psr.sprite.pivot.y, 0.01f, it.id + " 预览/落成 pivot Y 不一致");
                    Assert.AreEqual(bsr.flipX, psr.flipX, it.id + " 预览/落成 flipX 不一致");
                    List<Vector2> pp = RenderedPoly(preview, R114VisualFit.GroundPoly(e, orient), psr.flipX);
                    List<Vector2> bp = RenderedPoly(placed, R114VisualFit.GroundPoly(e, orient), bsr.flipX);
                    Assert.AreEqual(bp.Count, pp.Count);
                    for (int i = 0; i < bp.Count; i++)
                        Assert.AreEqual(0f, Vector2.Distance(bp[i], pp[i]), 0.001f, it.id + " 预览/落成接地轮廓不一致");
                    BoxCollider pbox = preview.GetComponent<BoxCollider>();
                    BoxCollider bbox = placed.GetComponent<BoxCollider>();
                    Assert.AreEqual(bbox.size.x, pbox.size.x, 0.001f, it.id + " 预览/落成碰撞盒宽不一致");
                    Assert.AreEqual(bbox.size.y, pbox.size.y, 0.001f, it.id + " 预览/落成碰撞盒高不一致");
                    Assert.AreEqual(bbox.center.x, pbox.center.x, 0.001f, it.id + " 预览/落成碰撞盒中心 X 不一致");
                    Assert.AreEqual(bbox.center.y, pbox.center.y, 0.001f, it.id + " 预览/落成碰撞盒中心 Y 不一致");
                    Transform pb = preview.transform.Find("InteractionBubble");
                    Transform bb = placed.transform.Find("InteractionBubble");
                    if (pb != null && bb != null)
                    {
                        Assert.AreEqual(bb.localPosition.x, pb.localPosition.x, 0.001f, it.id + " 预览/落成气泡 X 不一致");
                        Assert.AreEqual(bb.localPosition.y, pb.localPosition.y, 0.001f, it.id + " 预览/落成气泡 Y 不一致");
                    }
                    checkedCount++;
                }
                finally
                {
                    if (preview != null) UnityEngine.Object.DestroyImmediate(preview);
                    if (placed != null) UnityEngine.Object.DestroyImmediate(placed);
                }
            }
        }
        Assert.Greater(expected, 0, "应枚举到普通状态");
        Assert.AreEqual(expected, checkedCount, "预览/落成一致性应覆盖全部普通状态");
    }

    private class PlacedGround
    {
        public string id;
        public int w, h;
        public List<Vector2> poly;
    }

    [Test]
    public void AdjacentBuildings_RenderedGroundOverlapZero()
    {
        var placed = new List<PlacedGround>();
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (it.isTrue) continue;
            BuildingData data = R114Catalog.DataFor(it);
            foreach (int state in StatesFor(it, data))
            {
                R114VisualFit.Entry e = EntryForState(data, state);
                int orient = state & 1;
                Vector2Int fp = R56Storefront.Footprint(data, state);
                GameObject go = null;
                try
                {
                    go = Spawn(data, state);
                    List<Vector2> poly = RenderedPoly(go, R114VisualFit.GroundPoly(e, orient), go.GetComponent<SpriteRenderer>().flipX);
                    // 有效地面 = 渲染地面落在逻辑占地内的部分；容差内出格不算有效地面
                    List<Vector2> eff = ClipPoly(poly, RectPoly(0, 0, fp.x, fp.y));
                    float own = PolyArea(poly), effArea = PolyArea(eff), spill = own - effArea;
                    Assert.Greater(effArea, 0.02f, it.id + "_s" + state + " 有效地面为空");
                    if (e.cls == "prop" || e.cls == "lamp")
                    {
                        Assert.LessOrEqual(spill, own * 0.55f, it.id + "_s" + state + " 底座出格比例过大 spill=" + spill + " own=" + own);
                    }
                    else
                    {
                        Assert.AreEqual(own, effArea, 0.004f, it.id + "_s" + state + " 有效地面越出逻辑占地");
                    }
                    placed.Add(new PlacedGround { id = it.id + "_s" + state, w = fp.x, h = fp.y, poly = eff });
                }
                finally { if (go != null) UnityEngine.Object.DestroyImmediate(go); }
            }
        }
        Assert.Greater(placed.Count, 0, "应枚举到全部普通状态");
        int pairs = 0;
        for (int i = 0; i < placed.Count; i++)
        {
            for (int j = 0; j < placed.Count; j++)
            {
                if (i == j) continue;
                PlacedGround a = placed[i], b = placed[j];
                // a 置于原点，b 分别紧贴 a 右侧 (a.w,0) 与后侧 (0,a.h)：任一方有效地面重叠面积必须为 0
                float hx = PolyArea(ClipPoly(a.poly, RectPoly(a.w, 0, a.w + b.w, b.h)));
                float vy = PolyArea(ClipPoly(a.poly, RectPoly(0, a.h, b.w, a.h + b.h)));
                Assert.Less(hx, 1e-4f, "相邻(X)有效地面重叠 " + a.id + " / " + b.id + " area=" + hx);
                Assert.Less(vy, 1e-4f, "相邻(Y)有效地面重叠 " + a.id + " / " + b.id + " area=" + vy);
                pairs++;
            }
        }
        Assert.AreEqual(placed.Count * (placed.Count - 1), pairs, "相邻对检查应覆盖全部非自身组合");
    }

    [Test]
    public void Day10_DamagedAndCollapseFrames_ShareMainBuildingTransform()
    {
        var hasOrient1 = new Dictionary<string, bool>();
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (it.isTrue) continue;
            BuildingData d = R114Catalog.DataFor(it);
            List<int> st = StatesFor(it, d);
            bool o1 = false;
            foreach (int s in st) if ((s & 1) == 1) o1 = true;
            hasOrient1[it.id] = o1;
        }
        var tex = new Texture2D(1200, 1200, TextureFormat.RGBA32, false);
        tex.Apply();
        Sprite raw100 = null, raw500 = null;
        try
        {
            Vector2 normPivot = new Vector2(AnchorPxX / CanvasPx, (CanvasPx - AnchorPxYTop) / CanvasPx);
            raw100 = Sprite.Create(tex, new Rect(0, 0, CanvasPx, CanvasPx), normPivot, 100f, 0, SpriteMeshType.FullRect);
            raw500 = Sprite.Create(tex, new Rect(0, 0, CanvasPx, CanvasPx), normPivot, 500f, 0, SpriteMeshType.FullRect);
            Vector2[] probes = { new Vector2(0, 0), new Vector2(1200, 1200), new Vector2(900, 200), new Vector2(600, 50) };
            int checkedEntries = 0, checkedOrients = 0, expectedOrients = 0;
            foreach (R114VisualFit.Entry e in R114VisualFit.AllEntries())
            {
                bool o1 = false;
                hasOrient1.TryGetValue(e.id, out o1);
                checkedEntries++;
                expectedOrients += o1 ? 2 : 1;
                for (int orient = 0; orient < 2; orient++)
                {
                    if (orient == 1 && !o1) continue;
                    Sprite f100 = R114VisualFit.FitSprite(raw100, e.id, orient, 0.2f);
                    Sprite f500 = R114VisualFit.FitSprite(raw500, e.id, orient, 1f);
                    Assert.IsNotNull(f100, e.id + " 主精灵拟合为空");
                    Assert.IsNotNull(f500, e.id + " 受损/倒塌精灵拟合为空");
                    Assert.AreEqual(f100.pixelsPerUnit * 5f, f500.pixelsPerUnit, 0.01f, e.id + " 500PPU 应与 100PPU×0.2 等价");
                    foreach (Vector2 q in probes)
                    {
                        Vector3 w100 = new Vector3((q.x - f100.pivot.x) / f100.pixelsPerUnit * 0.2f, (q.y - f100.pivot.y) / f100.pixelsPerUnit * 0.2f, 0f);
                        Vector3 w500 = new Vector3((q.x - f500.pivot.x) / f500.pixelsPerUnit * 1f, (q.y - f500.pivot.y) / f500.pixelsPerUnit * 1f, 0f);
                        Assert.Less(Vector3.Distance(w100, w500), 0.002f, e.id + " 朝向" + orient + " 受损/倒塌首帧与主建筑世界位置偏差超过 1px");
                    }
                    checkedOrients++;
                    if (f100 != raw100) UnityEngine.Object.DestroyImmediate(f100);
                    if (f500 != raw500) UnityEngine.Object.DestroyImmediate(f500);
                }
            }
            Assert.AreEqual(R114VisualFit.AllEntries().Count, checkedEntries, "主建筑条目应覆盖全部配置");
            Assert.AreEqual(expectedOrients, checkedOrients, "朝向检查应覆盖全部可朝向条目");
            Assert.Greater(checkedEntries, 0, "主建筑条目数量");
            Assert.Greater(checkedOrients, 0, "朝向检查数量");
        }
        finally
        {
            if (raw100 != null) UnityEngine.Object.DestroyImmediate(raw100);
            if (raw500 != null) UnityEngine.Object.DestroyImmediate(raw500);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
