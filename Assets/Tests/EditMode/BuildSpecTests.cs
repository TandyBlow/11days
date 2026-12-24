// BuildSpecTests.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>R11.5 建筑占地规格回归：按场景真实等距网格检验运行时贴图/碰撞盒/接地轮廓与逻辑占地。</summary>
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
    private const float MaxUpscale = 4f / 3f;
    private const float Eps = 0.003f;

    // 明确未解决清单：待重绘 19 项、缺失正式美术 8 项
    private static readonly string[] ExpectedNeedsRedraw =
    {
        "stone_house", "row_house", "fish_shop", "flower_shop", "cafe", "pottery_shop", "coastal_restaurant",
        "bench", "r59_flower_vine_cabin", "r59_color_terrace", "r59_white_stone_cottage",
        "r60_flower_cart", "r60_vegetable_stall", "r60_ice_cream", "r60_dessert_house",
        "r60_clock_shop", "r60_instrument_shop", "r60_wine_bar", "r60_seafood_restaurant",
    };
    private static readonly string[] ExpectedMissingArt =
    {
        "apartment", "orchard", "fishery", "ranch", "well", "clinic", "market", "clock_tower",
    };
    private static readonly string[] WronglyFitInR114 =
    {
        "stone_house", "fish_shop", "pottery_shop", "r59_color_terrace",
        "r60_clock_shop", "r60_instrument_shop", "r60_seafood_restaurant",
    };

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
        gridRoot = new GameObject("R115SceneGrid");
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
        return cls == "ground_cover_organic" || cls == "landmark_circle" || cls == "building_open" ? IouOrganic : IouRect;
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

    private static bool Passes(Metrics m, string cls)
    {
        if (cls == "tree")
        {
            // 树木规则：树干接触点贴锚点、基部半径 ≤0.5 格；树冠外伸允许
            float cu = (m.u0 + m.u1) * 0.5f, cv = (m.v0 + m.v1) * 0.5f;
            return Mathf.Sqrt(cu * cu + cv * cv) <= TolCenter + Eps && m.W * 0.5f <= 0.5f + Eps;
        }
        if (cls == "lamp" || cls == "prop" || cls == "fence_wall") return m.maxOverflow <= TolOverflow + Eps;
        return Mathf.Abs(m.werr) <= TolW + Eps && Mathf.Abs(m.derr) <= TolD + Eps
               && m.center <= TolCenter + Eps && m.maxOverflow <= 0.004f
               && m.iou >= m.iouMin - Eps;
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

    private static GameObject Spawn(BuildingData data, int state)
    {
        GameObject go = UnityEngine.Object.Instantiate(data.prefab);
        go.transform.position = grid.GetWorldPosition(0, 0);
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
        if (e.cls == "placeholder")
        {
            Assert.Greater(box.size.x, 0f, label + " 占位碰撞盒 X");
            Assert.Greater(box.size.y, 0f, label + " 占位碰撞盒 Y");
            return;
        }
        Assert.AreEqual(0.2f, box.size.z, 0.001f, label + " 碰撞盒厚度");
        float cwX = box.center.x * r;
        float cwY = box.center.y * r;
        Assert.AreEqual(s * rawC.x * r + dx, cwX, 0.005f, label + " 碰撞盒中心 X 未跟随视觉偏移");
        Assert.AreEqual(s * rawC.y * r + dy, cwY, 0.005f, label + " 碰撞盒中心 Y 未跟随视觉偏移");
        Assert.IsTrue(box.enabled, label + " 碰撞盒未启用");
    }

    private static void AssertOneState(R114Catalog.Item it, BuildingData data, R114VisualFit.Entry e, int state,
        ref int passStates, ref int unresolvedStates, ref int clickChecked)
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
            R56Storefront store = go.GetComponent<R56Storefront>();
            Vector2Int fp = store != null ? R56Storefront.Footprint(data, state) : new Vector2Int(data.width, data.height);
            int ew = orient == 0 ? e.logicalW : e.logicalW1;
            int eh = orient == 0 ? e.logicalH : e.logicalH1;
            Assert.AreEqual(ew, fp.x, label + " 占地宽");
            Assert.AreEqual(eh, fp.y, label + " 占地高");
            AssertCollider(data, go, e, orient, state, label);

            Vector2Int fpFromEntry = store != null ? R56Storefront.Footprint(data, state) : new Vector2Int(data.width, data.height);
            Assert.AreEqual(fp, fpFromEntry, label + " Footprint 不一致");

            Sprite raw = RawSprite(fit);
            Assert.IsNotNull(raw, label + " 原画精灵为空");
            if (e.cls == "placeholder")
            {
                Assert.AreEqual("missing_art", e.status, label + " 占位状态");
                Vector3 centerW = go.transform.position + new Vector3(e.dx, e.dy, 0f);
                grid.WorldToCellUnits(centerW, out float cu, out float cv);
                Assert.AreEqual(fp.x * 0.5f, cu, 0.02f, label + " 占位菱形中心 X");
                Assert.AreEqual(fp.y * 0.5f, cv, 0.02f, label + " 占位菱形中心 Y");
                unresolvedStates++;
                return;
            }

            Assert.AreEqual(AnchorPxX, raw.pivot.x, 1f, label + " 原画 pivot X 不在 (600,1150)");
            Assert.AreEqual(CanvasPx - AnchorPxYTop, raw.pivot.y, 1f, label + " 原画 pivot Y 不在 (600,1150)");
            Assert.AreEqual(100f, raw.pixelsPerUnit, 0.01f, label + " 原画 PPU 非 100");
            float rootScale = data.prefab.transform.localScale.x;
            Assert.AreEqual(0.2f, rootScale, 0.001f, label + " prefab 根缩放非 0.2");

            float s = orient == 1 ? e.scale1 : e.scale;
            float dx = orient == 1 ? e.dx1 : e.dx;
            float dy = orient == 1 ? e.dy1 : e.dy;
            bool identity = Mathf.Abs(s - 1f) < 1e-6f && Mathf.Abs(dx) < 1e-6f && Mathf.Abs(dy) < 1e-6f;
            if (!identity)
            {
                Assert.IsFalse(R114VisualFit.IsIdentity(e, orient), label + " 非恒等配置");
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
            float eW = orient == 1 ? e.werr1 : e.werr;
            float eD = orient == 1 ? e.derr1 : e.derr;
            float eC = orient == 1 ? e.centerErr1 : e.centerErr;
            float eO = orient == 1 ? e.overflow1 : e.overflow;
            float eI = orient == 1 ? e.iou1 : e.iou;
            if (e.cls != "tree" && e.cls != "lamp")
            {
                Assert.AreEqual(eW, m.werr, 0.006f, label + " 运行时宽度误差与配置不符");
                Assert.AreEqual(eD, m.derr, 0.006f, label + " 运行时深度误差与配置不符");
                Assert.AreEqual(eC, m.center, 0.006f, label + " 运行时中心偏移与配置不符");
                Assert.AreEqual(eO, m.maxOverflow, 0.006f, label + " 运行时越界与配置不符");
                Assert.AreEqual(eI, m.iou, 0.03f, label + " 运行时 IoU 与配置不符");
            }

            bool pass = Passes(m, e.cls);
            string detail = string.Format(" w={0:0.00} d={1:0.00} werr={2:0.0%} derr={3:0.0%} center={4:0.000} ov={5:0.000} iou={6:0.000} min={7:0.00} [{8}/{9}]",
                m.W, m.D, m.werr, m.derr, m.center, m.maxOverflow, m.iou, m.iouMin, e.status, e.rule);
            if (e.status == "needs_redraw")
            {
                Assert.IsFalse(pass, label + " 标需要重绘的条目不应通过规则" + detail);
                unresolvedStates++;
            }
            else
            {
                Assert.IsTrue(pass, label + " 未通过占地规则" + detail);
                passStates++;
                if (e.status == "passed")
                {
                    Assert.AreEqual(1f, s, 1e-5f, label + " passed 应为恒等缩放");
                    Assert.AreEqual(0f, dx, 1e-5f, label + " passed 应为零 X 偏移");
                    Assert.AreEqual(0f, dy, 1e-5f, label + " passed 应为零 Y 偏移");
                }
            }
            Assert.IsTrue(!string.IsNullOrEmpty(e.rule), label + " 缺少规则标签");

            // 点击区域必须覆盖建筑接地中心
            BoxCollider box = go.GetComponent<BoxCollider>();
            Vector3 gcWorld = CellToWorld(fp.x * 0.5f, fp.y * 0.5f);
            float bx, by, bw, bh;
            BoxWorldRect(box, go.transform, out bx, out by, out bw, out bh);
            Assert.IsTrue(gcWorld.x >= bx - bw * 0.5f - 0.005f && gcWorld.x <= bx + bw * 0.5f + 0.005f
                       && gcWorld.y >= by - bh * 0.5f - 0.005f && gcWorld.y <= by + bh * 0.5f + 0.005f, label + " 碰撞盒未覆盖接地中心");
            clickChecked++;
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
        Assert.Greater(entries.Count, 0, "R115 视觉配置为空");

        var cfgStatus = new Dictionary<string, string>();
        foreach (R114VisualFit.Entry e in entries) cfgStatus[e.id] = e.status;
        var allowed = new HashSet<string> { "passed", "fixed_and_passed", "needs_redraw", "needs_design_decision", "missing_art", "uncertain", "inactive_legacy" };
        var redIds = new List<string>();
        var missIds = new List<string>();
        foreach (R114VisualFit.Entry e in entries)
        {
            Assert.IsTrue(allowed.Contains(e.status), e.id + " 非法状态 " + e.status);
            Assert.IsFalse(e.status == "aligned" || e.status == "fit", e.id + " 不得再用 aligned/fit 状态");
            if (e.status == "needs_redraw") redIds.Add(e.id);
            if (e.status == "missing_art") missIds.Add(e.id);
        }
        CollectionAssert.AreEquivalent(ExpectedNeedsRedraw, redIds, "需重绘清单与预期不符");
        CollectionAssert.AreEquivalent(ExpectedMissingArt, missIds, "缺失美术清单与预期不符");

        List<R114Catalog.Item> items = R114Catalog.All();
        int normal = 0, trueItems = 0;
        foreach (R114Catalog.Item it in items)
        {
            if (it.isTrue) trueItems++; else normal++;
            Assert.IsTrue(cfgStatus.ContainsKey(it.id), it.id + " 目录条目无视觉配置");
        }
        Assert.AreEqual(cfgStatus.Count, normal, "普通目录条目数应等于配置条目数");
        Assert.Greater(trueItems, 0, "应动态枚举到 NG+ 真版本");

        int stateCount = 0, passStates = 0, unresolvedStates = 0, clickChecked = 0;
        int expectedStates = 0;
        foreach (R114Catalog.Item it in items)
        {
            BuildingData data = R114Catalog.DataFor(it);
            Assert.IsNotNull(data, it.id + " BuildingData 缺失");
            Assert.IsNotNull(data.prefab, it.id + " prefab 缺失");
            R114VisualFit.Entry e = R114VisualFit.TryEntry(data.name);
            Assert.IsNotNull(e, data.name + " 缺少 R115 视觉配置");
            List<int> states = StatesFor(it, data);
            Assert.Greater(states.Count, 0, it.id + " 没有可枚举状态");
            expectedStates += states.Count;
            foreach (int state in states)
            {
                AssertOneState(it, data, e, state, ref passStates, ref unresolvedStates, ref clickChecked);
                stateCount++;
            }
        }
        Assert.AreEqual(expectedStates, stateCount, "动态枚举状态数");
        Assert.Greater(passStates, 0, "应有通过状态");
        Assert.Greater(unresolvedStates, 0, "应有明确未解决状态");
        Assert.AreEqual(clickChecked + MissingArtStateCount(items), stateCount, "点击检查应覆盖全部非占位状态");
    }

    private static int MissingArtStateCount(List<R114Catalog.Item> items)
    {
        int n = 0;
        foreach (R114Catalog.Item it in items)
        {
            R114VisualFit.Entry e = R114VisualFit.TryEntry(R114Catalog.DataFor(it).name);
            if (e != null && e.cls == "placeholder") n++;
        }
        return n;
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

        // 6×4 错配 6×6：等比 1.5 → 9×6 宽度超差；原样 6×4 深度不足
        Metrics b = Evaluate(RectPoly(0, 0, 6, 4), 6, 6, "building");
        Assert.Greater(Mathf.Abs(b.derr), TolD, "6×4 vs 6×6 深度应超差");
        Assert.Less(b.iou, IouRect, "6×4 vs 6×6 IoU 应不足");
        Assert.IsFalse(Passes(b, "building"));
        Metrics c = Evaluate(RectPoly(0, 0, 9, 6), 6, 6, "building");
        Assert.Greater(Mathf.Abs(c.werr), TolW, "9×6 vs 6×6 宽度应超差");
        Assert.IsFalse(Passes(c, "building"));

        // 用真实原画轮廓复核：stone_house 1.25 倍（≈5×5）对 4×6；r59_color_terrace 原样 ≈6×4 对 6×6
        foreach (R114VisualFit.Entry e in R114VisualFit.AllEntries())
        {
            if (e.id == "stone_house")
            {
                List<Vector2> raw = FlatToPoly(e.groundPoly0);
                List<Vector2> s125 = TransformPoly(raw, 1.25f, 2f - 1.25f * e.groundCenterU, 3f - 1.25f * e.groundCenterV);
                Metrics ms = Evaluate(s125, 4, 6, "building");
                Assert.IsFalse(Passes(ms, "building"), "stone_house 1.25 倍不得通过 4×6");
                Assert.IsFalse(Passes(Evaluate(raw, 4, 6, "building"), "building"));
            }
            if (e.id == "r59_color_terrace")
            {
                List<Vector2> raw = FlatToPoly(e.groundPoly0);
                Assert.IsFalse(Passes(Evaluate(raw, 6, 6, "building"), "building"), "r59_color_terrace 6×4 不得通过 6×6");
                Assert.IsTrue(e.status == "needs_redraw", "r59_color_terrace 应为 needs_redraw");
                Assert.IsTrue(e.needsRedraw);
            }
        }
    }

    private static List<Vector2> TransformPoly(List<Vector2> p, float s, float du, float dv)
    {
        var o = new List<Vector2>(p.Count);
        foreach (Vector2 q in p) o.Add(new Vector2(q.x * s + du, q.y * s + dv));
        return o;
    }

    [Test]
    public void R114Config_SevenWronglyFitItems_RejectedByR115Rule()
    {
        string path = "Assets/Resources/R114/visual_fit.json";
        Assert.IsTrue(File.Exists(path), "缺少 R11.4 旧配置对照文件");
        var oldCfg = JsonUtility.FromJson<R114VisualFit.Config>(File.ReadAllText(path));
        Assert.IsNotNull(oldCfg);
        var oldById = new Dictionary<string, R114VisualFit.Entry>();
        foreach (R114VisualFit.Entry e in oldCfg.entries) oldById[e.id] = e;
        var curById = new Dictionary<string, R114VisualFit.Entry>();
        foreach (R114VisualFit.Entry e in R114VisualFit.AllEntries()) curById[e.id] = e;

        foreach (string id in WronglyFitInR114)
        {
            R114VisualFit.Entry cur = curById[id];
            R114VisualFit.Entry old;
            Assert.IsTrue(oldById.TryGetValue(id, out old), id + " 旧配置缺失");
            List<Vector2> raw = FlatToPoly(cur.groundPoly0);
            float du = 3.5355339f * old.dx + 7.0710678f * old.dy;
            float dv = -3.5355339f * old.dx + 7.0710678f * old.dy;
            Metrics m = Evaluate(TransformPoly(raw, old.scale, du, dv), cur.logicalW, cur.logicalH, cur.cls);
            Assert.IsFalse(Passes(m, cur.cls), id + " R11.4 旧变换不应通过 R11.5 规则");
            Assert.AreEqual("needs_redraw", cur.status, id + " 当前应标 needs_redraw");
            Assert.IsTrue(cur.needsRedraw, id + " needsRedraw 应为 true");
            Assert.IsFalse(Passes(Evaluate(raw, cur.logicalW, cur.logicalH, cur.cls), cur.cls), id + " 原画本身不得通过规则");
        }
    }

    [Test]
    public void OrientationAndSwap_CoordinateTransformsConsistent()
    {
        int checkedOrient = 0, checkedSwap = 0;
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (it.isTrue) continue;
            BuildingData data = R114Catalog.DataFor(it);
            R114VisualFit.Entry e = R114VisualFit.TryEntry(data.name);
            List<int> states = StatesFor(it, data);
            if (states.Contains(1))
            {
                int state1 = states.Find(s => (s & 1) == 1);
                GameObject g0 = null, g1 = null;
                try
                {
                    g0 = Spawn(data, 0);
                    g1 = Spawn(data, state1);
                    SpriteRenderer sr0 = g0.GetComponent<SpriteRenderer>();
                    SpriteRenderer sr1 = g1.GetComponent<SpriteRenderer>();
                    Vector2Int fp0 = R56Storefront.Footprint(data, 0);
                    Vector2Int fp1 = R56Storefront.Footprint(data, state1);
                    List<Vector2> p0 = RenderedPoly(g0, R114VisualFit.GroundPoly(e, 0), sr0.flipX);
                    List<Vector2> p1 = RenderedPoly(g1, R114VisualFit.GroundPoly(e, 1), sr1.flipX);
                    Assert.IsTrue(p0.Count >= 3 && p1.Count >= 3, it.id + " 轮廓顶点不足");
                    if (e.cls != "ground_cover_rect" && e.cls != "landmark" && e.cls != "ground_cover_organic" && e.cls != "landmark_circle")
                    {
                        Assert.AreEqual(fp0.x, e.logicalW, it.id + " o0 逻辑宽");
                        Assert.AreEqual(fp0.y, e.logicalH, it.id + " o0 逻辑深");
                        Assert.AreEqual(fp1.x, e.logicalW1, it.id + " o1 逻辑宽");
                        Assert.AreEqual(fp1.y, e.logicalH1, it.id + " o1 逻辑深");
                    }
                    R56Storefront tmpl = data.prefab.GetComponent<R56Storefront>();
                    bool swap = tmpl != null && (tmpl.r59Mode || tmpl.r61Mode) && tmpl.r59SwapFootprint;
                    if (swap)
                    {
                        Assert.AreEqual(new Vector2Int(data.height, data.width), fp1, it.id + " 切轴朝向应交换宽高");
                        checkedSwap++;
                    }
                    checkedOrient++;
                }
                finally
                {
                    if (g0 != null) UnityEngine.Object.DestroyImmediate(g0);
                    if (g1 != null) UnityEngine.Object.DestroyImmediate(g1);
                }
            }
        }
        Assert.Greater(checkedOrient, 40, "双朝向检查数量");
        Assert.Greater(checkedSwap, 5, "切轴检查数量");
    }

    [Test]
    public void MoveAndRotate_KeepRenderedGroundConsistent()
    {
        int checkedMove = 0, checkedRotate = 0;
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (it.isTrue) continue;
            string id = it.id;
            if (id != "harbor_hut" && id != "garden_cabin" && id != "cafe" && id != "r59_grape_courtyard"
                && id != "r59_color_terrace" && id != "r60_barber" && id != "r61_bike_rack" && id != "r61_rose_arch"
                && id != "bench" && id != "flowerbed" && id != "road" && id != "r61_fence_white") continue;
            BuildingData data = R114Catalog.DataFor(it);
            R114VisualFit.Entry e = R114VisualFit.TryEntry(data.name);
            List<int> states = StatesFor(it, data);
            int state1 = states.Contains(1) ? 1 : 0;
            GameObject a = null, b = null;
            try
            {
                a = Spawn(data, 0);
                b = Spawn(data, 0);
                b.transform.position = grid.GetWorldPosition(17, 23);
                List<Vector2> pa = RenderedPoly(a, R114VisualFit.GroundPoly(e, 0), a.GetComponent<SpriteRenderer>().flipX);
                List<Vector2> pb = RenderedPoly(b, R114VisualFit.GroundPoly(e, 0), b.GetComponent<SpriteRenderer>().flipX);
                Assert.AreEqual(pa.Count, pb.Count, id + " 移动后顶点数");
                for (int i = 0; i < pa.Count; i++)
                {
                    Assert.AreEqual(17f, pb[i].x - pa[i].x, 0.002f, id + " 移动后占地 X 不一致");
                    Assert.AreEqual(23f, pb[i].y - pa[i].y, 0.002f, id + " 移动后占地 Y 不一致");
                }
                checkedMove++;

                if (state1 != 0)
                {
                    List<Vector2> p0 = RenderedPoly(a, R114VisualFit.GroundPoly(e, 0), a.GetComponent<SpriteRenderer>().flipX);
                    R56Storefront store = a.GetComponent<R56Storefront>();
                    R55Orientable ori = a.GetComponent<R55Orientable>();
                    R114VisualFit fit = a.GetComponent<R114VisualFit>();
                    if (store != null) store.SetState(1);
                    if (ori != null) ori.SetState(1);
                    fit.ApplyNow();
                    List<Vector2> p1 = RenderedPoly(a, R114VisualFit.GroundPoly(e, 1), a.GetComponent<SpriteRenderer>().flipX);
                    GameObject fresh = null;
                    try
                    {
                        fresh = Spawn(data, 1);
                        List<Vector2> pf = RenderedPoly(fresh, R114VisualFit.GroundPoly(e, 1), fresh.GetComponent<SpriteRenderer>().flipX);
                        Assert.AreEqual(pf.Count, p1.Count, id + " 旋转后顶点数");
                        for (int i = 0; i < pf.Count; i++)
                            Assert.AreEqual(0f, Vector2.Distance(pf[i], p1[i]), 0.002f, id + " 旋转后占地与新建不一致");
                    }
                    finally { if (fresh != null) UnityEngine.Object.DestroyImmediate(fresh); }
                    if (store != null) store.SetState(0);
                    if (ori != null) ori.SetState(0);
                    fit.ApplyNow();
                    List<Vector2> back = RenderedPoly(a, R114VisualFit.GroundPoly(e, 0), a.GetComponent<SpriteRenderer>().flipX);
                    for (int i = 0; i < p0.Count; i++)
                        Assert.AreEqual(0f, Vector2.Distance(p0[i], back[i]), 0.002f, id + " 旋转还原后占地不一致");
                    checkedRotate++;
                }
            }
            finally
            {
                if (a != null) UnityEngine.Object.DestroyImmediate(a);
                if (b != null) UnityEngine.Object.DestroyImmediate(b);
            }
        }
        Assert.Greater(checkedMove, 10, "移动检查数量");
        Assert.GreaterOrEqual(checkedRotate, 8, "旋转检查数量");
    }

    [Test]
    public void PreviewAndPlaced_FullVisualTransformMatch()
    {
        string[] ids = { "harbor_hut", "garden_cabin", "cafe", "r59_grape_courtyard", "r59_color_terrace", "r60_barber",
                         "r60_fish_stall", "r61_bike_rack", "r61_stone_well", "r61_fence_white", "bench", "flowerbed", "fountain", "road" };
        int checkedCount = 0;
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (it.isTrue || Array.IndexOf(ids, it.id) < 0) continue;
            BuildingData data = R114Catalog.DataFor(it);
            R114VisualFit.Entry e = R114VisualFit.TryEntry(data.name);
            foreach (int state in StatesFor(it, data))
            {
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
        Assert.AreEqual(26, checkedCount, "预览/落成一致性检查数量");
    }

    private class PlacedGround
    {
        public string id;
        public int x, y, w, h;
        public List<Vector2> poly;
    }

    [Test]
    public void AdjacentBuildings_RenderedGroundOverlapZero()
    {
        R114Catalog.Item[] all = R114Catalog.All().ToArray();
        var placed = new List<PlacedGround>();
        Action<string, int, int> placeRow = (id, x0, y0) =>
        {
            R114Catalog.Item it = null;
            foreach (R114Catalog.Item c in all) if (!c.isTrue && c.id == id) { it = c; break; }
            Assert.IsNotNull(it, "目录缺少 " + id);
            BuildingData data = R114Catalog.DataFor(it);
            R114VisualFit.Entry e = R114VisualFit.TryEntry(data.name);
            GameObject go = null;
            try
            {
                go = Spawn(data, 0);
                go.transform.position = grid.GetWorldPosition(x0, y0);
                go.GetComponent<R114VisualFit>().ApplyNow();
                List<Vector2> poly = RenderedPoly(go, R114VisualFit.GroundPoly(e, 0), go.GetComponent<SpriteRenderer>().flipX);
                float inside = PolyArea(ClipPoly(poly, RectPoly(x0, y0, x0 + data.width, y0 + data.height)));
                Assert.AreEqual(PolyArea(poly), inside, 0.005f, id + " 接地轮廓越出逻辑占地");
                placed.Add(new PlacedGround { id = id, x = x0, y = y0, w = data.width, h = data.height, poly = poly });
            }
            finally { if (go != null) UnityEngine.Object.DestroyImmediate(go); }
        };
        string[] row1 = { "harbor_hut", "harbor_hut", "garden_cabin", "bakery", "grocery", "r59_grape_courtyard",
                          "courtyard_house", "villa", "r60_barber", "r59_fisher_cottage", "r60_fish_stall", "r60_lemonade_cart" };
        int x = 0;
        foreach (string id in row1)
        {
            R114Catalog.Item it = null;
            foreach (R114Catalog.Item c in all) if (!c.isTrue && c.id == id) { it = c; break; }
            BuildingData d = R114Catalog.DataFor(it);
            placeRow(id, x, 0);
            x += d.width;
        }
        // 第二行与第一行纵向贴边（y = 6）
        string[] row2 = { "harbor_hut", "grocery", "r60_barber" };
        x = 0;
        foreach (string id in row2)
        {
            R114Catalog.Item it = null;
            foreach (R114Catalog.Item c in all) if (!c.isTrue && c.id == id) { it = c; break; }
            BuildingData d = R114Catalog.DataFor(it);
            placeRow(id, x, 6);
            x += d.width;
        }
        int pairs = 0;
        for (int i = 0; i < placed.Count; i++)
        {
            for (int j = 0; j < placed.Count; j++)
            {
                if (i == j) continue;
                PlacedGround a = placed[i], b = placed[j];
                if (Mathf.Abs(a.x + a.w / 2 - (b.x + b.w / 2)) > 12 || Mathf.Abs(a.y + a.h / 2 - (b.y + b.h / 2)) > 12) continue;
                // 邻居轮廓已证明位于其逻辑矩形内，用该矩形裁剪 a 的轮廓即可判定是否重叠
                float inter = PolyArea(ClipPoly(a.poly, RectPoly(b.x, b.y, b.x + b.w, b.y + b.h)));
                Assert.Less(inter, 1e-4f, "相邻建筑地面重叠 " + a.id + "@" + a.x + "," + a.y + " / " + b.id + "@" + b.x + "," + b.y);
                pairs++;
            }
        }
        Assert.Greater(pairs, 30, "相邻对检查数量");
    }

    [Test]
    public void Day10_DamagedAndCollapseFrames_ShareMainBuildingTransform()
    {
        var tex = new Texture2D(1200, 1200, TextureFormat.RGBA32, false);
        tex.Apply();
        Sprite raw100 = null, raw500 = null;
        try
        {
            Vector2 normPivot = new Vector2(AnchorPxX / CanvasPx, (CanvasPx - AnchorPxYTop) / CanvasPx);
            raw100 = Sprite.Create(tex, new Rect(0, 0, CanvasPx, CanvasPx), normPivot, 100f, 0, SpriteMeshType.FullRect);
            raw500 = Sprite.Create(tex, new Rect(0, 0, CanvasPx, CanvasPx), normPivot, 500f, 0, SpriteMeshType.FullRect);
            Vector2[] probes = { new Vector2(0, 0), new Vector2(1200, 1200), new Vector2(900, 200), new Vector2(600, 50) };
            int checkedEntries = 0, checkedOrients = 0;
            foreach (R114VisualFit.Entry e in R114VisualFit.AllEntries())
            {
                if (e.cls == "placeholder") continue;
                bool[] orients = e.rawW1 > 0 ? new[] { true, true } : new[] { true, false };
                checkedEntries++;
                for (int orient = 0; orient < 2; orient++)
                {
                    if (!orients[orient]) continue;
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
            Assert.Greater(checkedEntries, 80, "主建筑条目数量");
            Assert.Greater(checkedOrients, 120, "朝向检查数量");
        }
        finally
        {
            if (raw100 != null) UnityEngine.Object.DestroyImmediate(raw100);
            if (raw500 != null) UnityEngine.Object.DestroyImmediate(raw500);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
