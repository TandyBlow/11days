using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>R11.7.1 返修素材接入验收：测量结果一致性、拟合零越界、误接入拦截、朝向镜像。</summary>
public class R1171ReworkAcceptanceTests
{
    private const float CellPx = 70.710678f;
    private const float HalfCellPx = 35.355339f;
    private const float AnchorPxX = 600f;
    private const float AnchorPxYTop = 1150f;
    private const float CanvasPx = 1200f;
    private const float MaxUpscale = 4f / 3f;
    private const float TolW = 0.05f;
    private const float TolD = 0.05f;
    private const float TolCenter = 0.15f;
    private const float TolOverflow = 0.15f;
    private const float IouRect = 0.90f;
    private const float IouOrganic = 0.75f;
    private const float Eps = 0.003f;

    private static readonly string[] InstalledIds =
    {
        "clinic", "garden_cabin", "r60_ice_cream", "r60_lemonade_cart", "r60_wine_bar", "stilt_house"
    };

    private static string Root
    {
        get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
    }

    // ------------------------------------------------------------ CSV

    private static List<string> ParseCsvLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool q = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (q)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else q = false;
                }
                else sb.Append(c);
            }
            else if (c == '"') q = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Length = 0; }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }

    private static List<Dictionary<string, string>> ReadCsv(string name)
    {
        return ReadCsvAt(Path.Combine(Root, "Tools", "r1171", "out", name));
    }

    private static List<Dictionary<string, string>> ReadCsvAt(string path)
    {
        Assert.IsTrue(File.Exists(path), "缺少审计文件 " + path);
        string[] lines = File.ReadAllLines(path, Encoding.UTF8);
        var rows = new List<Dictionary<string, string>>();
        if (lines.Length == 0) return rows;
        List<string> head = ParseCsvLine(lines[0].TrimStart('﻿'));
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            List<string> c = ParseCsvLine(lines[i]);
            var d = new Dictionary<string, string>();
            for (int k = 0; k < head.Count; k++) d[head[k]] = k < c.Count ? c[k] : "";
            rows.Add(d);
        }
        return rows;
    }

    private static float F(Dictionary<string, string> r, string k)
    {
        return float.Parse(r[k], CultureInfo.InvariantCulture);
    }

    private static string Sha16(string fullPath)
    {
        using (var sha = SHA256.Create())
        using (var fs = File.OpenRead(fullPath))
            return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant().Substring(0, 16);
    }

    // ------------------------------------------------------------ 几何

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
        return p == null || p.Count < 3 ? 0f : Mathf.Abs(SignedArea(p));
    }

    private static List<Vector2> ClipPoly(List<Vector2> subject, List<Vector2> clip)
    {
        if (SignedArea(clip) < 0f) { clip = new List<Vector2>(clip); clip.Reverse(); }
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

    private class Metrics
    {
        public float W, D, werr, derr, center, maxOverflow, iou, iouMin;
    }

    private static float IouMinFor(string cls)
    {
        if (cls == "ground_cover_organic" || cls == "landmark_circle" || cls == "building_open") return IouOrganic;
        if (cls == "bench") return 0.30f;
        if (cls == "prop" || cls == "fence_wall" || cls == "tree" || cls == "lamp" || cls == "well") return 0f;
        return IouRect;
    }

    private static Metrics Eval(List<Vector2> p, int wl, int hl, string cls)
    {
        var m = new Metrics { iouMin = IouMinFor(cls) };
        float u0 = float.MaxValue, v0 = float.MaxValue, u1 = float.MinValue, v1 = float.MinValue;
        foreach (Vector2 q in p)
        {
            u0 = Mathf.Min(u0, q.x); u1 = Mathf.Max(u1, q.x);
            v0 = Mathf.Min(v0, q.y); v1 = Mathf.Max(v1, q.y);
        }
        m.W = u1 - u0; m.D = v1 - v0;
        m.werr = (m.W - wl) / wl; m.derr = (m.D - hl) / hl;
        float cu = (u0 + u1) * 0.5f, cv = (v0 + v1) * 0.5f;
        m.center = Mathf.Sqrt((cu - wl * 0.5f) * (cu - wl * 0.5f) + (cv - hl * 0.5f) * (cv - hl * 0.5f));
        m.maxOverflow = Mathf.Max(Mathf.Max(Mathf.Max(0f, -u0), Mathf.Max(0f, u1 - wl)), Mathf.Max(Mathf.Max(0f, -v0), Mathf.Max(0f, v1 - hl)));
        float ai = PolyArea(ClipPoly(p, new List<Vector2> { new Vector2(0, 0), new Vector2(wl, 0), new Vector2(wl, hl), new Vector2(0, hl) }));
        float ap = PolyArea(p), al = wl * hl;
        float union = ap + al - ai;
        m.iou = union > 1e-9f ? ai / union : 0f;
        return m;
    }

    private static bool Passes(Metrics m, string cls)
    {
        if (cls == "prop" || cls == "fence_wall") return m.maxOverflow <= TolOverflow + Eps;
        if (cls == "tree" || cls == "lamp" || cls == "bench" || cls == "well")
            return m.maxOverflow <= TolOverflow + Eps && m.iou >= m.iouMin - Eps;
        return Mathf.Abs(m.werr) <= TolW + Eps && Mathf.Abs(m.derr) <= TolD + Eps
               && m.center <= TolCenter + Eps && m.maxOverflow <= TolOverflow + Eps && m.iou >= m.iouMin - Eps;
    }

    private static List<Vector2> FlatToPoly(float[] flat)
    {
        var pts = new List<Vector2>();
        if (flat == null) return pts;
        for (int i = 0; i + 1 < flat.Length; i += 2) pts.Add(new Vector2(flat[i], flat[i + 1]));
        return pts;
    }

    private static Metrics EvalFit(R114VisualFit.Entry e, int orient)
    {
        float s = orient == 1 ? e.scale1 : e.scale;
        float dx = orient == 1 ? e.dx1 : e.dx;
        float dy = orient == 1 ? e.dy1 : e.dy;
        float du = 3.5355339f * dx + 7.0710678f * dy;
        float dv = -3.5355339f * dx + 7.0710678f * dy;
        float[] raw = R114VisualFit.GroundPoly(e, orient);
        var pts = new List<Vector2>();
        for (int i = 0; i + 1 < raw.Length; i += 2) pts.Add(new Vector2(raw[i] * s + du, raw[i + 1] * s + dv));
        string cls = e.cls;
        return Eval(pts, orient == 1 ? e.logicalW1 : e.logicalW, orient == 1 ? e.logicalH1 : e.logicalH, cls);
    }

    // ------------------------------------------------------------ 测试

    [Test]
    public void Audit_All33SpritesMeasured_VerdictsAndCountsConsistent()
    {
        List<Dictionary<string, string>> rows = ReadCsv("R1171_geometry_audit.csv");
        Assert.AreEqual(33, rows.Count, "33 张返修素材应全部独立测量");
        Assert.AreEqual(19, rows.Count(r => r["status_pack"] == "candidate"), "candidate 数量");
        Assert.AreEqual(14, rows.Count(r => r["status_pack"] == "review"), "review 数量");
        int installed = 0;
        foreach (Dictionary<string, string> r in rows)
        {
            string s = r["sprite"];
            Assert.IsFalse(string.IsNullOrEmpty(r["decision"]), s + " 缺少决策");
            Assert.Greater(F(r, "rawW"), 0f, s + " 宽度未测");
            Assert.Greater(F(r, "rawD"), 0f, s + " 深度未测");
            float body = F(r, "body_max_deg"), roof = F(r, "roof_max_deg");
            string expectVerdict = (body > 5f || roof > 8f) ? "misaligned" : (body > 3f || roof > 5f) ? "needs_review" : "aligned";
            Assert.AreEqual(expectVerdict, r["orientation_verdict"], s + " 方向判定与阈值不符");
            bool isInstalled = r["decision"].StartsWith("installed", StringComparison.Ordinal);
            if (isInstalled)
            {
                installed++;
                Assert.IsTrue(r["fit_status"] == "passed" || r["fit_status"] == "fixed_and_passed", s + " 已接入状态异常 " + r["fit_status"]);
                Assert.LessOrEqual(F(r, "s_fit"), MaxUpscale + 1e-4f, s + " 放大超 4/3");
                Assert.LessOrEqual(Mathf.Abs(F(r, "post_werr_pct")), 5.0f, s + " 拟合后宽度超差");
                Assert.LessOrEqual(Mathf.Abs(F(r, "post_derr_pct")), 5.0f, s + " 拟合后深度超差");
                Assert.GreaterOrEqual(F(r, "post_iou"), F(r, "iou_min") - 0.002f, s + " 拟合后 IoU 不足");
            }
            else
            {
                Assert.IsTrue(r["decision"].StartsWith("held_", StringComparison.Ordinal) || r["decision"].StartsWith("rejected_", StringComparison.Ordinal), s + " 未接入决策类型异常");
                Assert.IsFalse(string.IsNullOrEmpty(r["decision_reason"]), s + " 未接入缺少原因");
                if (r["fit_status"] == "needs_redraw")
                {
                    bool breach = F(r, "body_max_deg") > 3f || F(r, "roof_max_deg") > 5f || F(r, "iou") < F(r, "iou_min") - 0.002f
                        || Mathf.Abs(F(r, "werr_pct")) > 5.0f || Mathf.Abs(F(r, "derr_pct")) > 5.0f
                        || F(r, "max_overflow") > 1e-6f || F(r, "center_offset") > 0.15f;
                    Assert.IsTrue(breach, s + " 标为需重绘但无几何/方向越界");
                }
                else
                {
                    Assert.AreEqual("fixed_and_passed", r["fit_status"], s + " 未接入但拟合状态异常");
                }
            }
        }
        Assert.AreEqual(9, installed, "接入精灵数（候选 6 建筑 9 朝向）");
        var ids = new HashSet<string>(rows.Where(r => r["decision"].StartsWith("installed", StringComparison.Ordinal)).Select(r => r["resource_id"]));
        CollectionAssert.AreEquivalent(InstalledIds, ids.ToList(), "接入资源集合");
    }

    [Test]
    public void VisualFit_InstalledEntriesRefitPassWithZeroOverflow()
    {
        var byId = new Dictionary<string, R114VisualFit.Entry>();
        foreach (R114VisualFit.Entry e in R114VisualFit.AllEntries()) byId[e.id] = e;
        foreach (string id in InstalledIds)
        {
            Assert.IsTrue(byId.ContainsKey(id), id + " 缺少视觉配置");
            R114VisualFit.Entry e = byId[id];
            Assert.IsTrue(e.origin == "R116_new" || e.origin == "R115_retained", id + " origin 应保留 R11.5/11.6 标记: " + e.origin);
            Assert.AreEqual("fixed_and_passed", e.status, id + " 应为拟合通过");
            Assert.IsTrue((e.basis ?? "").StartsWith("R11.7.1", StringComparison.Ordinal), id + " 缺少 R11.7.1 测量依据");
            Assert.IsFalse(e.needsRedraw, id + " 不应标记 needsRedraw");
            for (int o = 0; o < 2; o++)
            {
                float s = o == 1 ? e.scale1 : e.scale;
                Assert.Greater(s, 0f, id + " 缩放非正");
                Assert.LessOrEqual(s, MaxUpscale + 1e-4f, id + " 缩放超 4/3");
                Metrics m = EvalFit(e, o);
                string label = id + "_o" + o;
                Assert.IsTrue(Passes(m, e.cls), label + " 拟合后未通过规则");
                Assert.LessOrEqual(m.maxOverflow, 0.004f, label + " 拟合后仍越出逻辑占地");
                Assert.LessOrEqual(m.center, 0.01f, label + " 拟合后未居中");
                Assert.AreEqual(o == 1 ? e.werr1 : e.werr, m.werr, 0.006f, label + " 记录 werr 与重算不符");
                Assert.AreEqual(o == 1 ? e.derr1 : e.derr, m.derr, 0.006f, label + " 记录 derr 与重算不符");
                Assert.AreEqual(o == 1 ? e.overflow1 : e.overflow, m.maxOverflow, 0.006f, label + " 记录 overflow 与重算不符");
                Assert.AreEqual(o == 1 ? e.iou1 : e.iou, m.iou, 0.03f, label + " 记录 iou 与重算不符");
            }
        }
        List<Dictionary<string, string>> rows = ReadCsv("R1171_geometry_audit.csv");
        foreach (Dictionary<string, string> r in rows)
        {
            if (!r["decision"].StartsWith("installed", StringComparison.Ordinal)) continue;
            R114VisualFit.Entry e = byId[r["resource_id"]];
            Assert.AreEqual(int.Parse(r["logical_w"]), e.logicalW, r["resource_id"] + " 逻辑占地被改动");
            Assert.AreEqual(int.Parse(r["logical_h"]), e.logicalH, r["resource_id"] + " 逻辑占地被改动");
        }
    }

    [Test]
    public void NonInstalledCandidates_NotReplacedOnDisk()
    {
        List<Dictionary<string, string>> map = ReadCsv("R1171_mapping.csv");
        Assert.AreEqual(33, map.Count, "映射表行数");
        var byId = new Dictionary<string, R114VisualFit.Entry>();
        foreach (R114VisualFit.Entry e in R114VisualFit.AllEntries()) byId[e.id] = e;
        var r121 = new Dictionary<string, string>();
        string r121Path = Path.Combine(Root, "Tools", "r121", "out", "R121_art_install.csv");
        Assert.IsTrue(File.Exists(r121Path), "缺少 R12.1 接入清单 " + r121Path);
        foreach (Dictionary<string, string> x in ReadCsvAt(r121Path))
            r121[x["target"]] = x["new_sha256"];
        var installedIds = new HashSet<string>();
        int superseded = 0;
        foreach (Dictionary<string, string> r in map)
        {
            string sp = r["sprite"];
            string oldPath = r["old_path"];
            string full = Path.Combine(Root, oldPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), sp + " 基线文件缺失 " + oldPath);
            string cur = Sha16(full);
            bool inst = r["decision"].StartsWith("installed", StringComparison.Ordinal);
            if (inst)
            {
                installedIds.Add(r["resource_id"]);
                Assert.AreEqual(r["new_sha256"], cur, sp + " 已接入但磁盘不是新稿");
            }
            else if (r121.ContainsKey(oldPath))
            {
                // R12.1 正式重绘稿替换 R11.7.1 暂缓/拒绝候选
                Assert.AreEqual(r121[oldPath].Substring(0, 16), cur, sp + " 已由 R12.1 新稿替换但磁盘不符");
                superseded++;
            }
            else
            {
                Assert.AreEqual(r["old_sha256"], cur, sp + " 未接入却被替换（误接入）");
            }
        }
        Assert.GreaterOrEqual(superseded, 20, "R12.1 应替换 R11.7.1 遗留的未接入重绘稿");
        CollectionAssert.AreEquivalent(InstalledIds, installedIds.ToList(), "映射表接入集合");
        foreach (R114VisualFit.Entry e in R114VisualFit.AllEntries())
        {
            bool marked = (e.basis ?? "").StartsWith("R11.7.1", StringComparison.Ordinal);
            Assert.AreEqual(installedIds.Contains(e.id), marked, e.id + " visual_fit 返修标记与接入集合不一致");
        }
        // 明确暂缓/拒绝的候选不得带拟合标记
        foreach (string id in new[] { "cafe", "flower_shop", "r60_fish_stall", "r60_clock_shop", "r60_instrument_shop",
                     "r60_seafood_restaurant", "r59_white_stone_cottage", "fish_shop", "harbor_hut", "villa", "courtyard_house", "coastal_restaurant" })
        {
            Assert.IsTrue(byId.ContainsKey(id), id + " 条目缺失");
            Assert.IsFalse((byId[id].basis ?? "").StartsWith("R11.7.1", StringComparison.Ordinal), id + " 暂缓候选不应带 R11.7.1 拟合");
        }
    }

    [Test]
    public void RectangularOrientation_MirrorAndFootprintSwapConsistent()
    {
        List<Dictionary<string, string>> rows = ReadCsv("R1171_geometry_audit.csv");
        var byId = rows.GroupBy(r => r["resource_id"]).ToDictionary(g => g.Key, g => g.ToList());
        int pairs = 0, consistent = 0, inconsistent = 0;
        foreach (var kv in byId)
        {
            List<Dictionary<string, string>> rs = kv.Value;
            if (rs.Count != 2) continue;
            Dictionary<string, string> o0 = rs.First(r => r["sprite"].EndsWith("_o0", StringComparison.Ordinal));
            Dictionary<string, string> o1 = rs.First(r => r["sprite"].EndsWith("_o1", StringComparison.Ordinal));
            pairs++;
            float mirrorErr = Mathf.Max(Mathf.Abs(F(o0, "rawW") - F(o1, "rawD")), Mathf.Abs(F(o0, "rawD") - F(o1, "rawW")));
            if (mirrorErr <= 0.02f)
            {
                consistent++;
                Assert.AreEqual(F(o0, "body_max_deg"), F(o1, "body_max_deg"), 0.5f, kv.Key + " 镜像前后主体方向误差应接近");
                Assert.AreEqual(int.Parse(o0["logical_w"]), int.Parse(o1["logical_h"]), kv.Key + " o1 逻辑尺寸应为 o0 镜像");
                Assert.AreEqual(int.Parse(o0["logical_h"]), int.Parse(o1["logical_w"]), kv.Key + " o1 逻辑尺寸应为 o0 镜像");
                if (o0["decision"].StartsWith("installed", StringComparison.Ordinal))
                    Assert.IsTrue(o1["decision"].StartsWith("installed", StringComparison.Ordinal), kv.Key + " 成对朝向应同时接入或同时暂缓");
            }
            else
            {
                inconsistent++;
                Assert.IsFalse(o1["decision"].StartsWith("installed", StringComparison.Ordinal), kv.Key + " o1 与 o0 非镜像却被接入");
                Assert.IsTrue(o1["orientation_verdict"] != "aligned" || o1["decision"].IndexOf("direction", StringComparison.Ordinal) >= 0
                    || o1["decision"].IndexOf("appearance", StringComparison.Ordinal) >= 0, kv.Key + " o1 镜像不一致未被标记");
            }
        }
        Assert.GreaterOrEqual(consistent, 6, "应枚举到镜像一致的成对朝向素材");
        Assert.GreaterOrEqual(inconsistent, 4, "应枚举到 o1 镜像不一致的素材");

        var items = R114Catalog.All();
        Func<string, BuildingData> dataOf = id =>
        {
            R114Catalog.Item it = items.First(x => !x.isTrue && x.id == id);
            return R114Catalog.DataFor(it);
        };
        BuildingData white = dataOf("r59_white_stone_cottage");
        R56Storefront ws = white.prefab.GetComponent<R56Storefront>();
        Assert.IsNotNull(ws, "白石头小屋缺少 R56Storefront");
        Assert.IsTrue(ws.r59SwapFootprint, "白石头小屋 o1 应交换占地");
        Assert.AreEqual(new Vector2Int(4, 6), R56Storefront.Footprint(white, 0), "白石头小屋 o0 占地");
        Assert.AreEqual(new Vector2Int(6, 4), R56Storefront.Footprint(white, 1), "白石头小屋 o1 占地");

        BuildingData clock = dataOf("r60_clock_shop");
        R56Storefront cs = clock.prefab.GetComponent<R56Storefront>();
        Assert.IsTrue(cs.r60Mode && !cs.r59SwapFootprint, "钟表店应为 R60 不交换占地");
        Assert.AreEqual(new Vector2Int(6, 4), R56Storefront.Footprint(clock, 0), "钟表店 o0 占地");
        Assert.AreEqual(new Vector2Int(6, 4), R56Storefront.Footprint(clock, 1), "钟表店 o1 占地不得被旋转");

        foreach (string id in new[] { "r60_wine_bar", "r60_ice_cream", "r60_lemonade_cart", "stilt_house", "garden_cabin", "clinic" })
        {
            BuildingData d = dataOf(id);
            Vector2Int f0 = R56Storefront.Footprint(d, 0);
            Assert.AreEqual(new Vector2Int(d.width, d.height), f0, id + " 逻辑占地与数据不一致");
            if (R114VisualFit.TryEntry(d.name) != null)
            {
                R114VisualFit.Entry e = R114VisualFit.TryEntry(d.name);
                Assert.AreEqual(e.logicalW, f0.x, id + " 视觉条目逻辑宽与运行时占地不一致");
                Assert.AreEqual(e.logicalH, f0.y, id + " 视觉条目逻辑深与运行时占地不一致");
            }
        }
    }

    [Test]
    public void InstalledSprites_RuntimeAssetsAndSharedTextureRefs()
    {
        List<Dictionary<string, string>> map = ReadCsv("R1171_mapping.csv");
        var guids = new HashSet<string>();
        int checkedFiles = 0;
        foreach (Dictionary<string, string> r in map)
        {
            if (!r["decision"].StartsWith("installed", StringComparison.Ordinal)) continue;
            string rel = r["old_path"];
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(rel);
            Assert.IsNotNull(sp, r["sprite"] + " 精灵加载失败 " + rel);
            Assert.AreEqual(1200, sp.texture.width, r["sprite"] + " 贴图宽非 1200");
            Assert.AreEqual(1200, sp.texture.height, r["sprite"] + " 贴图高非 1200");
            Assert.AreEqual(600f, sp.pivot.x, 1f, r["sprite"] + " pivot X 不在 (600,50)");
            Assert.AreEqual(50f, sp.pivot.y, 1f, r["sprite"] + " pivot Y 不在 (600,50)");
            Assert.AreEqual(100f, sp.pixelsPerUnit, 0.01f, r["sprite"] + " PPU 非 100");
            string meta = File.ReadAllLines(Path.Combine(Root, rel + ".meta")).First(l => l.StartsWith("guid:", StringComparison.Ordinal)).Substring(5).Trim();
            Assert.IsTrue(guids.Add(meta), r["sprite"] + " GUID 重复 " + meta);
            checkedFiles++;
        }
        Assert.AreEqual(9, checkedFiles, "接入朝向精灵数");

        // 无铺装 np 孪生文件与普通文件同图（同一新稿写入两处）
        foreach (string b in new[] { "r60_lemonade_cart_o0", "r60_lemonade_cart_o1" })
        {
            string normal = Path.Combine(Root, "Assets/Resources/R60/Sprites", b + ".png");
            string np = Path.Combine(Root, "Assets/Resources/R60/Sprites", b + "_np.png");
            Assert.IsTrue(File.Exists(normal) && File.Exists(np), b + " np 孪生缺失");
            Assert.AreEqual(Sha16(normal), Sha16(np), b + " 新稿应同时覆盖普通与 np 文件");
            string g1 = File.ReadAllLines(normal + ".meta").First(l => l.StartsWith("guid:", StringComparison.Ordinal));
            string g2 = File.ReadAllLines(np + ".meta").First(l => l.StartsWith("guid:", StringComparison.Ordinal));
            Assert.AreNotEqual(g1, g2, b + " 普通与 np 应保持独立引用");
        }

        var items = R114Catalog.All();
        foreach (string id in InstalledIds)
        {
            R114Catalog.Item it = items.First(x => !x.isTrue && x.id == id);
            BuildingData d = R114Catalog.DataFor(it);
            SpriteRenderer sr = d.prefab.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr != null ? sr.sprite : null, id + " prefab 精灵为空");
            Assert.IsNotNull(sr.sprite.texture, id + " prefab 贴图缺失");
            Assert.AreEqual(1200, sr.sprite.texture.width, id + " prefab 贴图宽");
            R114VisualFit.Entry e = R114VisualFit.TryEntry(d.name);
            Assert.IsNotNull(e, id + " 缺视觉配置");
            Assert.AreEqual(0.2f, Mathf.Abs(d.prefab.transform.localScale.x), 0.001f, id + " prefab 根缩放异常");
        }
    }
}
