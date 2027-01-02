using System.Collections.Generic;
using EconomyR3;
using UnityEngine;

// R12.3 手动施工阶段外观：用阶段施工图替换正式建筑外观，不改占地/碰撞/碰撞盒。
public static class R123ConstructionVisual
{
    private const string ChildName = "[R123Construction]";

    private class StageCfg
    {
        public string sprite;
        public float anchorX = 0.5f, anchorY = 0.04f, scale = 1f;
    }

    private class EntryCfg
    {
        public StageCfg[] stages;
    }

    private static Dictionary<string, EntryCfg> byBid;
    private static Dictionary<string, EntryCfg> byVariantKey;
    private static bool loaded;
    private static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();
    private static readonly Dictionary<Sprite, float> topFracCache = new Dictionary<Sprite, float>();
    private static readonly Dictionary<Sprite, Vector4> opaqueUvCache = new Dictionary<Sprite, Vector4>();
    private static readonly HashSet<string> warned = new HashSet<string>();

    private static void LoadConfigs()
    {
        if (loaded) return;
        loaded = true;
        byBid = new Dictionary<string, EntryCfg>();
        byVariantKey = new Dictionary<string, EntryCfg>();
        var ta = Resources.Load<TextAsset>("R123/construction_config");
        if (ta == null) return;
        try
        {
            var root = J.Obj(ER3Json.Parse(ta.text));
            var blds = J.Obj(root, "buildings");
            if (blds != null)
                foreach (var kv in blds)
                {
                    EntryCfg e = ParseEntry(kv.Value);
                    if (e != null) byBid[kv.Key] = e;
                }
            var vars = J.Obj(root, "variants");
            if (vars != null)
                foreach (var kv in vars)
                {
                    var vd = J.Obj(kv.Value);
                    if (vd == null) continue;
                    foreach (var vk in vd)
                    {
                        EntryCfg e = ParseEntry(vk.Value);
                        if (e == null) continue;
                        string bid = kv.Key;
                        string vkey = vk.Key;
                        byVariantKey[bid + "|" + vkey] = e;
                        // R56: v1_o0 -> 同建筑 v 和 o 分开存；R59/R60: o0 / o0_np 拼完整资源名
                        if (!vkey.StartsWith("v"))
                            byVariantKey[bid + "_" + vkey] = e;
                    }
                }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[R123] construction_config invalid: " + e.Message);
        }
    }

    private static EntryCfg ParseEntry(object o)
    {
        var d = J.Obj(o);
        if (d == null) return null;
        var arr = J.Arr(d, "sprites");
        if (arr == null || arr.Count == 0) return null;
        var e = new EntryCfg { stages = new StageCfg[arr.Count] };
        for (int i = 0; i < arr.Count; i++)
        {
            var sd = J.Obj(arr[i]);
            if (sd == null) continue;
            var st = new StageCfg
            {
                sprite = J.Str(sd, "sprite", ""),
                scale = (float)J.Num(sd, "scale", 1.0),
            };
            var an = J.Arr(sd, "anchor");
            if (an != null && an.Count >= 2)
            {
                st.anchorX = (float)J.Num(an[0], 0.5);
                st.anchorY = (float)J.Num(an[1], 0.04);
            }
            e.stages[i] = st;
        }
        return e;
    }

    private static Sprite LoadSprite(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (spriteCache.TryGetValue(path, out var sp)) return sp;
        sp = Resources.Load<Sprite>(path);
        spriteCache[path] = sp;
        return sp;
    }

    private static EntryCfg FindEntry(BuildingInstance inst, ER3Building b)
    {
        R56Storefront store = inst.GetComponent<R56Storefront>();
        if (store != null)
        {
            int o = store.Orientation;
            if (store.R59Mode)
            {
                EntryCfg e;
                if (byVariantKey.TryGetValue(store.spritePrefix + "_o" + o, out e)) return e;
                return null;
            }
            if (store.R60Mode)
            {
                string name = store.spritePrefix + "_o" + o;
                EntryCfg e;
                if (byVariantKey.TryGetValue(name + "_np", out e)) return e;
                if (byVariantKey.TryGetValue(name, out e)) return e;
                return null;
            }
            string vkey = "v" + store.Variant + "_o" + o;
            EntryCfg ve;
            if (byVariantKey.TryGetValue((b.bid ?? "") + "|" + vkey, out ve)) return ve;
            return null;
        }
        EntryCfg be;
        if (b.bid != null && byBid.TryGetValue(b.bid, out be)) return be;
        return null;
    }

    public static bool IsStaged(BuildingInstance inst, ER3Building b)
    {
        return inst != null && b != null && b.d != null && b.state == 0 && !b.is_road
            && (b.d.cat == "residence" || b.d.cat == "commerce")
            && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
            && EconomyR3Runtime.Instance.engine.manual;
    }

    private static void WarnOnce(string key)
    {
        if (warned.Add(key ?? "")) Debug.LogWarning("[R123] construction sprite missing: " + key);
    }

    public static void Set(BuildingInstance inst, ER3Building b)
    {
        if (inst == null || b == null || b.d == null) return;
        LoadConfigs();
        Transform child = inst.transform.Find(ChildName);
        var main = inst.GetComponent<SpriteRenderer>();
        bool staged = IsStaged(inst, b);
        int holdStage;
        bool holding = R1236ConstructionSmoke.TryHold(inst, out holdStage);
        if (!staged && !holding)
        {
            R1236ConstructionSmoke.CancelHold(inst);
            if (child != null)
            {
                var old = child.GetComponent<SpriteRenderer>();
                if (old != null) old.enabled = false;
                child.gameObject.SetActive(false);
            }
            if (main != null && !main.enabled) main.enabled = true;
            return;
        }

        EntryCfg entry = FindEntry(inst, b);
        Sprite sprite = null;
        float ax = 0.5f, ay = 0.10f, sc = 1f;
        if (entry != null && entry.stages != null && entry.stages.Length > 0)
        {
            int stageForVisual = holding ? holdStage : b.build_stage;
            int idx = Mathf.Clamp(stageForVisual, 0, entry.stages.Length - 1);
            StageCfg st = entry.stages[idx];
            sprite = st != null ? LoadSprite(st.sprite) : null;
            if (sprite != null && st != null)
            {
                ax = st.anchorX; ay = st.anchorY; sc = st.scale;
            }
        }
        if (sprite == null)
        {
            WarnOnce(b.bid);
            // 缺阶段图时保留上一张或本体，不回退通用道具
            if (child == null || !child.gameObject.activeSelf)
            {
                if (!holding && main != null && !main.enabled) main.enabled = true;
            }
            return;
        }

        if (child == null)
        {
            var go = new GameObject(ChildName);
            go.SetActive(false);
            go.transform.SetParent(inst.transform, false);
            child = go.transform;
            var sr = go.AddComponent<SpriteRenderer>();
            if (main != null)
            {
                sr.sortingLayerID = main.sortingLayerID;
                sr.sortingOrder = main.sortingOrder + 2;
            }
            else sr.sortingOrder = 1000;
        }
        // 先关本体再亮工地子图，避免任何一帧同时显示
        if (main != null && main.enabled) main.enabled = false;
        child.gameObject.SetActive(true);
        var renderer = child.GetComponent<SpriteRenderer>();
        if (renderer.sprite != sprite)
        {
            renderer.sprite = sprite;
        }
        renderer.sortingLayerID = main != null ? main.sortingLayerID : renderer.sortingLayerID;
        renderer.sortingOrder = main != null ? main.sortingOrder + 2 : 1000;
        var rect = sprite.rect;
        float wUnits = rect.width / sprite.pixelsPerUnit * sc;
        float hUnits = rect.height / sprite.pixelsPerUnit * sc;
        Vector3 anchorLocal = new Vector3((ax - 0.5f) * wUnits, (ay - 0.5f) * hUnits, 0f);
        Vector3 targetLocal = Vector3.zero;
        if (main != null && main.transform != inst.transform)
        {
            targetLocal = inst.transform.InverseTransformPoint(main.transform.position);
        }
        child.localPosition = targetLocal - anchorLocal;
        child.localScale = new Vector3(sc, sc, 1f);
    }

    public static Sprite StageSprite(BuildingInstance inst, ER3Building b, int stage)
    {
        if (inst == null || b == null || b.d == null) return null;
        LoadConfigs();
        EntryCfg entry = FindEntry(inst, b);
        if (entry == null || entry.stages == null || entry.stages.Length == 0) return null;
        int idx = Mathf.Clamp(stage, 0, entry.stages.Length - 1);
        StageCfg st = entry.stages[idx];
        return st != null ? LoadSprite(st.sprite) : null;
    }

    public static Bounds MainSpriteBounds(BuildingInstance inst)
    {
        Bounds b = new Bounds(inst != null ? inst.transform.position : Vector3.zero, Vector3.zero);
        if (inst == null) return b;
        SpriteRenderer main = inst.GetComponent<SpriteRenderer>();
        if (main == null || main.sprite == null) return b;
        Sprite sp = main.sprite;
        Rect r = sp.rect;
        float ppu = Mathf.Max(0.01f, sp.pixelsPerUnit);
        Vector3 ls = main.transform.lossyScale;
        Vector3 center = main.transform.TransformPoint(new Vector3((r.width * 0.5f - sp.pivot.x) / ppu, (r.height * 0.5f - sp.pivot.y) / ppu, 0f));
        return new Bounds(center, new Vector3(r.width / ppu * Mathf.Abs(ls.x), r.height / ppu * Mathf.Abs(ls.y), 0f));
    }

    // 阶段图在世界中的包围盒（不修改实例，供尘雾覆盖范围计算）
    public static Bounds StageWorldBounds(BuildingInstance inst, ER3Building b, int stage)
    {
        Bounds fallback = MainSpriteBounds(inst);
        if (inst == null || b == null || b.d == null) return fallback;
        LoadConfigs();
        EntryCfg entry = FindEntry(inst, b);
        if (entry == null || entry.stages == null || entry.stages.Length == 0) return fallback;
        int idx = Mathf.Clamp(stage, 0, entry.stages.Length - 1);
        StageCfg st = entry.stages[idx];
        Sprite sp = st != null ? LoadSprite(st.sprite) : null;
        if (sp == null) return fallback;
        Rect r = sp.rect;
        float wUnits = r.width / sp.pixelsPerUnit * st.scale;
        float hUnits = r.height / sp.pixelsPerUnit * st.scale;
        Vector3 anchorLocal = new Vector3((st.anchorX - 0.5f) * wUnits, (st.anchorY - 0.5f) * hUnits, 0f);
        Vector3 targetLocal = Vector3.zero;
        SpriteRenderer main = inst.GetComponent<SpriteRenderer>();
        if (main != null && main.transform != inst.transform)
            targetLocal = inst.transform.InverseTransformPoint(main.transform.position);
        Vector3 center = inst.transform.TransformPoint(targetLocal - anchorLocal);
        Vector3 ls = inst.transform.lossyScale;
        return new Bounds(center, new Vector3(wUnits * Mathf.Abs(ls.x), hUnits * Mathf.Abs(ls.y), 0f));
    }

    // 贴图不透明包围盒（相对 sprite 矩形的归一化坐标 x0,y0,x1,y1）
    public static bool OpaqueUvRect(Sprite sprite, out float u0, out float v0, out float u1, out float v1)
    {
        u0 = 0f; v0 = 0f; u1 = 1f; v1 = 1f;
        if (sprite == null) return false;
        Vector4 c;
        if (opaqueUvCache.TryGetValue(sprite, out c))
        {
            if (c.x < 0f) return false;
            u0 = c.x; v0 = c.y; u1 = c.z; v1 = c.w;
            return true;
        }
        bool ok = false;
        try
        {
            Texture2D tex = sprite.texture;
            Rect tr = sprite.textureRect;
            if (tex != null && tex.isReadable && tr.width > 0.5f && tr.height > 0.5f)
            {
                Color32[] px = tex.GetPixels32();
                int x0 = Mathf.Clamp(Mathf.RoundToInt(tr.x), 0, tex.width - 1);
                int x1 = Mathf.Clamp(Mathf.RoundToInt(tr.x + tr.width), 1, tex.width);
                int y0 = Mathf.Clamp(Mathf.RoundToInt(tr.y), 0, tex.height - 1);
                int y1 = Mathf.Clamp(Mathf.RoundToInt(tr.y + tr.height), 1, tex.height);
                int minX = x1, maxX = x0 - 1, minY = y1, maxY = y0 - 1;
                for (int y = y0; y < y1; y++)
                {
                    int row = y * tex.width;
                    for (int x = x0; x < x1; x++)
                    {
                        if (px[row + x].a <= 8) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
                if (maxX >= minX && maxY >= minY && tr.width > 0.5f && tr.height > 0.5f)
                {
                    u0 = (minX - tr.x) / tr.width;
                    u1 = (maxX + 1f - tr.x) / tr.width;
                    v0 = (minY - tr.y) / tr.height;
                    v1 = (maxY + 1f - tr.y) / tr.height;
                    ok = true;
                }
            }
        }
        catch { ok = false; }
        opaqueUvCache[sprite] = ok ? new Vector4(u0, v0, u1, v1) : new Vector4(-1f, -1f, -1f, -1f);
        return ok;
    }

    private static Bounds ShrinkByOpaque(Bounds full, Sprite sp, bool flipX)
    {
        float u0, v0, u1, v1;
        if (!OpaqueUvRect(sp, out u0, out v0, out u1, out v1)) return full;
        if (flipX) { float t = u0; u0 = 1f - u1; u1 = 1f - t; }
        float x0 = full.min.x + full.size.x * Mathf.Clamp01(u0);
        float x1 = full.min.x + full.size.x * Mathf.Clamp01(u1);
        float y0 = full.min.y + full.size.y * Mathf.Clamp01(v0);
        float y1 = full.min.y + full.size.y * Mathf.Clamp01(v1);
        Bounds b = new Bounds();
        b.SetMinMax(new Vector3(x0, y0, full.center.z - 0.001f), new Vector3(x1, y1, full.center.z + 0.001f));
        return b;
    }

    public static Bounds StageOpaqueWorldBounds(BuildingInstance inst, ER3Building b, int stage)
    {
        Bounds full = StageWorldBounds(inst, b, stage);
        if (inst == null || b == null || b.d == null) return full;
        LoadConfigs();
        EntryCfg entry = FindEntry(inst, b);
        Sprite sp = null;
        if (entry != null && entry.stages != null && entry.stages.Length > 0)
        {
            int idx = Mathf.Clamp(stage, 0, entry.stages.Length - 1);
            StageCfg st = entry.stages[idx];
            sp = st != null ? LoadSprite(st.sprite) : null;
        }
        if (sp == null)
        {
            SpriteRenderer main = inst.GetComponent<SpriteRenderer>();
            return main != null ? ShrinkByOpaque(MainSpriteBounds(inst), main.sprite, main.flipX) : full;
        }
        return ShrinkByOpaque(full, sp, false);
    }

    public static Bounds MainOpaqueWorldBounds(BuildingInstance inst)
    {
        Bounds full = MainSpriteBounds(inst);
        if (inst == null) return full;
        SpriteRenderer main = inst.GetComponent<SpriteRenderer>();
        return main != null ? ShrinkByOpaque(full, main.sprite, main.flipX) : full;
    }

    // ---------- 可见顶部（不透明像素顶端），供图标与锤子气泡定位

    private static float OpaqueTopFraction(Sprite sprite)
    {
        if (sprite == null) return 1f;
        float cached;
        if (topFracCache.TryGetValue(sprite, out cached)) return cached;
        float frac = 1f;
        try
        {
            Texture2D tex = sprite.texture;
            Rect tr = sprite.textureRect;
            if (tex != null && tex.isReadable && tr.height > 0.5f)
            {
                Color32[] px = tex.GetPixels32();
                int x0 = Mathf.Clamp(Mathf.RoundToInt(tr.x), 0, tex.width - 1);
                int x1 = Mathf.Clamp(Mathf.RoundToInt(tr.x + tr.width), 1, tex.width);
                int y0 = Mathf.Clamp(Mathf.RoundToInt(tr.y), 0, tex.height - 1);
                int y1 = Mathf.Clamp(Mathf.RoundToInt(tr.y + tr.height), 1, tex.height);
                for (int y = y1 - 1; y >= y0; y--)
                {
                    int row = y * tex.width;
                    bool hit = false;
                    for (int x = x0; x < x1; x++)
                    {
                        if (px[row + x].a > 32) { hit = true; break; }
                    }
                    if (hit)
                    {
                        frac = (y - tr.y + 1f) / tr.height;
                        break;
                    }
                }
            }
        }
        catch { frac = 1f; }
        frac = Mathf.Clamp01(frac);
        topFracCache[sprite] = frac;
        return frac;
    }

    private static SpriteRenderer VisibleRenderer(BuildingInstance inst)
    {
        if (inst == null) return null;
        Transform child = inst.transform.Find(ChildName);
        if (child != null && child.gameObject.activeInHierarchy)
        {
            var csr = child.GetComponent<SpriteRenderer>();
            if (csr != null && csr.enabled && csr.sprite != null) return csr;
        }
        var main = inst.GetComponent<SpriteRenderer>();
        if (main != null && main.sprite != null) return main;
        return null;
    }

    // 可见贴图不透明像素的顶端世界坐标；施工阶段图优先，忽略阴影与禁用渲染器
    public static Vector3 VisibleTopWorld(BuildingInstance inst, out Bounds bounds)
    {
        bounds = new Bounds(inst != null ? inst.transform.position : Vector3.zero, Vector3.zero);
        if (inst == null) return Vector3.up * 0.8f;
        SpriteRenderer sr = VisibleRenderer(inst);
        if (sr == null || sr.sprite == null) return inst.transform.position + Vector3.up * 0.8f;
        Sprite sp = sr.sprite;
        float frac = OpaqueTopFraction(sp);
        Rect r = sp.rect;
        float ppu = Mathf.Max(0.01f, sp.pixelsPerUnit);
        float sw = Mathf.Abs(sr.transform.lossyScale.x);
        float sy = Mathf.Abs(sr.transform.lossyScale.y);
        float pivotX = sp.pivot.x, pivotY = sp.pivot.y;
        float lx = (r.width * 0.5f - pivotX) / ppu;
        float ly = (r.height * 0.5f - pivotY) / ppu;
        Vector3 center = sr.transform.TransformPoint(new Vector3(lx, ly, 0f));
        float halfW = r.width / ppu * 0.5f * sw;
        float halfH = r.height / ppu * 0.5f * sy;
        bounds = new Bounds(center, new Vector3(halfW * 2f, halfH * 2f, 0f));
        float localTop = (frac * r.height - pivotY) / ppu;
        float topY = sr.transform.position.y + localTop * sy;
        return new Vector3(center.x, topY, sr.transform.position.z);
    }

    public static void ResetCache()
    {
        loaded = false;
        spriteCache.Clear();
        topFracCache.Clear();
        opaqueUvCache.Clear();
        warned.Clear();
        R1236ConstructionSmoke.ClearAll();
    }
}

// R12.4.1 施工尘雾：0-0.6s 扬尘，0.6s 满遮挡切图，0.6-1.9s 遮挡，1.9-3.0s 消散；按模拟时间推进
public class R1236ConstructionSmoke : MonoBehaviour
{
    public const float SwapTime = 0.6f;
    public const float HoldUntil = 1.9f;
    public const float TotalTime = 3.0f;
    private const int PuffCount = 12;

    private class Puff
    {
        public Transform tr;
        public SpriteRenderer sr;
        public Vector3 vel;
        public float startAt, life, diameter, baseA;
        public Color col;
    }

    private class DustLayer
    {
        public Transform tr;
        public SpriteRenderer sr;
        public Vector3 pos;
        public Vector3 scale;
        public float alpha, spread, lift;
        public bool isBase, cover;
    }

    private struct Pending
    {
        public int prevStage;
        public R1236ConstructionSmoke runner;
    }

    private static readonly Dictionary<BuildingInstance, Pending> pending = new Dictionary<BuildingInstance, Pending>();
    private static readonly Dictionary<BuildingInstance, R1236ConstructionSmoke> runners = new Dictionary<BuildingInstance, R1236ConstructionSmoke>();
    private static readonly Dictionary<BuildingInstance, int> playCounts = new Dictionary<BuildingInstance, int>();
    private static Texture2D puffTex;
    private static Sprite puffSprite;
    private static Sprite coverSprite, baseSprite;
    private static bool spritesLoaded;

    public static int TotalPlays { get; private set; }

    private BuildingInstance inst;
    private int prevStage;
    private bool swapped;
    private float elapsed;
    private float coverAlpha;
    private Bounds visibleBounds;
    private Bounds coverBounds;
    private readonly List<DustLayer> layers = new List<DustLayer>();
    private readonly List<Puff> puffs = new List<Puff>();

    public float Elapsed { get { return elapsed; } }
    public bool SwapDone { get { return swapped; } }
    public float Remaining { get { return Mathf.Max(0f, TotalTime - elapsed); } }
    public float CoverAlpha { get { return coverAlpha; } }
    public int DustLayerCount { get { return layers.Count; } }
    public Bounds VisibleBounds { get { return visibleBounds; } }
    public Bounds CoverBounds { get { return coverBounds; } }
    public string Phase
    {
        get
        {
            if (elapsed < SwapTime) return "rise";
            if (!swapped) return "swap";
            return elapsed < HoldUntil ? "hold" : "dissipate";
        }
    }

    // 尘雾未到切换时刻时，阶段图仍显示旧进度
    public static bool TryHold(BuildingInstance inst, out int prevStage)
    {
        prevStage = 0;
        Pending p;
        if (inst == null || !pending.TryGetValue(inst, out p) || p.runner == null) return false;
        if (p.runner.swapped) return false;
        prevStage = p.prevStage;
        return true;
    }

    // 只取消未切图的挂起，已切图的消散继续播完
    public static void CancelHold(BuildingInstance inst)
    {
        if (inst == null) return;
        Pending p;
        if (!pending.TryGetValue(inst, out p)) return;
        pending.Remove(inst);
        if (p.runner != null && !p.runner.swapped) DestroyRunner(inst, p.runner);
    }

    public static void Clear(BuildingInstance inst)
    {
        if (inst == null) return;
        Pending p;
        if (pending.TryGetValue(inst, out p))
        {
            pending.Remove(inst);
            if (p.runner != null) DestroyRunner(inst, p.runner);
        }
        R1236ConstructionSmoke r;
        if (runners.TryGetValue(inst, out r))
        {
            runners.Remove(inst);
            if (r != null) r.DestroySelf();
        }
    }

    public static void ClearAll()
    {
        var list = new List<R1236ConstructionSmoke>(runners.Values);
        foreach (var kv in pending)
            if (kv.Value.runner != null && !list.Contains(kv.Value.runner)) list.Add(kv.Value.runner);
        foreach (var r in list) if (r != null) r.DestroySelf();
        pending.Clear();
        runners.Clear();
        playCounts.Clear();
        TotalPlays = 0;
    }

    private static void DestroyRunner(BuildingInstance inst, R1236ConstructionSmoke r)
    {
        if (r == null) return;
        R1236ConstructionSmoke cur;
        if (runners.TryGetValue(inst, out cur) && cur == r) runners.Remove(inst);
        r.DestroySelf();
    }

    public static void Play(BuildingInstance inst, ER3Building b)
    {
        if (inst == null || b == null) return;
        int prev = b.build_stage - 1;
        Pending old;
        if (pending.TryGetValue(inst, out old) && old.runner != null && !old.runner.swapped) prev = old.prevStage;
        Clear(inst);
        prev = Mathf.Max(0, prev);
        var root = new GameObject("[R1236Smoke]");
        var sm = root.AddComponent<R1236ConstructionSmoke>();
        sm.inst = inst;
        sm.prevStage = prev;
        sm.BuildDust(b, prev);
        sm.SpawnPuffs(b);
        runners[inst] = sm;
        pending[inst] = new Pending { prevStage = prev, runner = sm };
        TotalPlays++;
        int pc;
        playCounts.TryGetValue(inst, out pc);
        playCounts[inst] = pc + 1;
    }

    public static int PlayCount(BuildingInstance inst)
    {
        int c;
        return inst != null && playCounts.TryGetValue(inst, out c) ? c : 0;
    }

    public static bool DebugActive(BuildingInstance inst)
    {
        return Runner(inst) != null;
    }

    public static R1236ConstructionSmoke Runner(BuildingInstance inst)
    {
        if (inst == null) return null;
        R1236ConstructionSmoke r;
        return runners.TryGetValue(inst, out r) ? r : null;
    }

    public static bool TryDebug(BuildingInstance inst, out float elapsed, out float remaining, out float coverAlpha,
        out bool swapDone, out int dustLayers, out string phase, out Bounds coverBounds, out Bounds visibleBounds)
    {
        R1236ConstructionSmoke r = Runner(inst);
        if (r == null)
        {
            elapsed = 0f; remaining = 0f; coverAlpha = 0f; swapDone = false; dustLayers = 0; phase = "none";
            coverBounds = new Bounds(); visibleBounds = new Bounds();
            return false;
        }
        elapsed = r.elapsed; remaining = r.Remaining; coverAlpha = r.coverAlpha; swapDone = r.swapped;
        dustLayers = r.layers.Count; phase = r.Phase; coverBounds = r.coverBounds; visibleBounds = r.visibleBounds;
        return true;
    }

    private void DestroySelf()
    {
        if (this != null && gameObject != null) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        Pending p;
        if (inst != null && pending.TryGetValue(inst, out p) && p.runner == this) pending.Remove(inst);
        R1236ConstructionSmoke r;
        if (inst != null && runners.TryGetValue(inst, out r) && r == this) runners.Remove(inst);
    }

    private void Teardown()
    {
        Pending p;
        if (inst != null && pending.TryGetValue(inst, out p) && p.runner == this) pending.Remove(inst);
        R1236ConstructionSmoke r;
        if (inst != null && runners.TryGetValue(inst, out r) && r == this) runners.Remove(inst);
        DestroySelf();
    }

    private static float SimDt()
    {
        float s = MobileUIR5.R5TimeControl.Scale;
        if (s <= 0f) return 0f;
        return Time.deltaTime * s;
    }

    private void Update()
    {
        if (inst == null)
        {
            Teardown();
            return;
        }
        float dt = SimDt();
        elapsed += dt;
        if (!swapped && elapsed >= SwapTime)
        {
            swapped = true;
            Pending p;
            if (pending.TryGetValue(inst, out p) && p.runner == this) pending.Remove(inst);
            ER3Building b = null;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt != null && rt.engine != null) rt.engine.by_uid.TryGetValue(inst.Er3Uid, out b);
            if (b != null) R123ConstructionVisual.Set(inst, b);
        }
        UpdateVisuals(elapsed);
        UpdatePuffs(elapsed, dt);
        if (elapsed >= TotalTime) Teardown();
    }

    private void UpdateVisuals(float t)
    {
        float e, s, diss;
        if (t < SwapTime)
        {
            float u = Mathf.Clamp01(t / SwapTime);
            e = u * u * (3f - 2f * u);
            coverAlpha = e;
            s = Mathf.Lerp(0.72f, 1f, e);
            diss = 0f;
        }
        else if (t < HoldUntil)
        {
            float u = (t - SwapTime) / (HoldUntil - SwapTime);
            e = 1f;
            coverAlpha = 1f;
            s = Mathf.Lerp(1f, 1.03f, u);
            diss = 0f;
        }
        else
        {
            float u = Mathf.Clamp01((t - HoldUntil) / (TotalTime - HoldUntil));
            e = 1f;
            coverAlpha = 1f - u * u * (3f - 2f * u);
            s = Mathf.Lerp(1.03f, 1.22f, u);
            diss = u;
        }
        for (int i = 0; i < layers.Count; i++)
        {
            DustLayer l = layers[i];
            if (l.tr == null || l.sr == null) continue;
            float a;
            Vector3 p = l.pos;
            if (l.isBase)
            {
                float bx = t < SwapTime ? Mathf.Lerp(0.55f, 1f, e)
                    : (t < HoldUntil ? Mathf.Lerp(1f, 1.04f, (t - SwapTime) / (HoldUntil - SwapTime)) : Mathf.Lerp(1.04f, 1f + l.spread, diss));
                float by = t < SwapTime ? Mathf.Lerp(0.75f, 1f, e) : 1f - 0.18f * diss;
                l.tr.localScale = new Vector3(l.scale.x * bx, l.scale.y * by, 1f);
                a = t < SwapTime ? e * l.alpha : (t < HoldUntil ? l.alpha : l.alpha * Mathf.Pow(1f - diss, 1.3f));
                if (t < SwapTime) p.y -= l.lift * 0.5f * (1f - e);
                else if (t > HoldUntil) p.y += l.lift * diss;
            }
            else
            {
                l.tr.localScale = l.scale * s;
                a = t < SwapTime ? e * l.alpha : (t < HoldUntil ? l.alpha : l.alpha * Mathf.Pow(1f - diss, 1.3f));
                if (t < SwapTime) p.y -= l.lift * 0.6f * (1f - e);
                else if (t > HoldUntil) p.y += l.lift * diss;
            }
            l.tr.position = p;
            l.sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        }
    }

    private void UpdatePuffs(float t, float dt)
    {
        for (int i = 0; i < puffs.Count; i++)
        {
            Puff p = puffs[i];
            float local = t - p.startAt;
            if (local < 0f) continue;
            float u = local / p.life;
            if (u >= 1f)
            {
                if (p.sr != null && p.sr.enabled) p.sr.enabled = false;
                continue;
            }
            float fade = u < 0.12f ? u / 0.12f : 1f - (u - 0.12f) / 0.88f;
            Color c = p.col;
            c.a = p.baseA * Mathf.Clamp01(fade);
            if (p.sr != null) p.sr.color = c;
            float scale = p.diameter * Mathf.Lerp(0.85f, 1.25f, u);
            if (p.tr != null)
            {
                p.tr.localScale = new Vector3(scale, scale, 1f);
                p.tr.position += p.vel * dt;
            }
        }
    }

    private static void LoadDustSprites()
    {
        if (spritesLoaded) return;
        spritesLoaded = true;
        coverSprite = Resources.Load<Sprite>("R1241/UI/dust_cover");
        baseSprite = Resources.Load<Sprite>("R1241/UI/dust_base");
    }

    private void AddLayer(Sprite sp, int layer, int order, Vector3 pos, Vector3 localScale, float alpha, float spread, float lift, bool isBase, bool cover, bool flipX)
    {
        var go = new GameObject(isBase ? "DustBase" : "DustCover");
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        go.transform.localScale = localScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        sr.flipX = flipX;
        sr.color = new Color(1f, 1f, 1f, 0f);
        layers.Add(new DustLayer { tr = go.transform, sr = sr, pos = pos, scale = localScale, alpha = alpha, spread = spread, lift = lift, isBase = isBase, cover = cover });
    }

    private void AddFittedLayer(Sprite sp, int layer, int order, Vector3 opaqueCenter, float targetW, float targetH,
        float alpha, float spread, float lift, bool isBase, bool flipX)
    {
        float u0, v0, u1, v1;
        R123ConstructionVisual.OpaqueUvRect(sp, out u0, out v0, out u1, out v1);
        float ci = Mathf.Max(0.01f, sp.rect.width / Mathf.Max(0.01f, sp.pixelsPerUnit));
        float cj = Mathf.Max(0.01f, sp.rect.height / Mathf.Max(0.01f, sp.pixelsPerUnit));
        float ow = Mathf.Max(0.001f, ci * (u1 - u0));
        float oh = Mathf.Max(0.001f, cj * (v1 - v0));
        float lx = targetW / ow, ly = targetH / oh;
        float ocx = ((u0 + u1) * 0.5f - 0.5f) * ci;
        float ocy = ((v0 + v1) * 0.5f - 0.5f) * cj;
        Vector3 pos = opaqueCenter - new Vector3(ocx * lx * (flipX ? -1f : 1f), ocy * ly, 0f);
        AddLayer(sp, layer, order, pos, new Vector3(lx, ly, 1f), alpha, spread, lift, isBase, !isBase, flipX);
        if (!isBase) AccumulateCover(opaqueCenter, targetW, targetH);
    }

    private void BuildDust(ER3Building b, int prev)
    {
        SpriteRenderer main = inst.GetComponent<SpriteRenderer>();
        int layer = main != null ? main.sortingLayerID : SortingLayer.NameToID("Building");
        int order0 = main != null ? main.sortingOrder : 1000;

        Bounds vbOld = R123ConstructionVisual.StageOpaqueWorldBounds(inst, b, prev);
        Bounds vbNew = b.state == 0 ? R123ConstructionVisual.StageOpaqueWorldBounds(inst, b, b.build_stage)
                                    : R123ConstructionVisual.MainOpaqueWorldBounds(inst);
        visibleBounds = vbOld;
        if (vbNew.size.x > 0.01f && vbNew.size.y > 0.01f) visibleBounds.Encapsulate(vbNew);
        if (visibleBounds.size.x < 0.08f) visibleBounds.Expand(new Vector3(0.08f, 0f, 0f));
        if (visibleBounds.size.y < 0.08f) visibleBounds.Expand(new Vector3(0f, 0.08f, 0f));
        coverBounds = new Bounds(visibleBounds.center, Vector3.zero);

        LoadDustSprites();
        float W = visibleBounds.size.x, H = visibleBounds.size.y;
        float cx = visibleBounds.center.x, cy = visibleBounds.center.y;
        float mx = W * 0.02f + 0.012f, my = H * 0.02f + 0.012f;
        float tw = W + mx * 2f, th = H + my * 2f;
        int seed = unchecked((inst.Er3Uid + 1) * 73856093 ^ (b.build_stage + 3) * 19349663 ^ (TotalPlays + 1) * 83492791);
        var rng = new System.Random(seed);
        if (coverSprite != null)
        {
            if (tw > th * 1.3f)
            {
                int cols = Mathf.Clamp(Mathf.CeilToInt(tw / th * 0.75f), 1, 3);
                float segW = tw / cols;
                for (int i = 0; i < cols; i++)
                {
                    float x = cx - tw * 0.5f + segW * (i + 0.5f);
                    float y = cy + (float)(rng.NextDouble() - 0.5) * H * 0.02f;
                    AddFittedLayer(coverSprite, layer, order0 + 6 + i, new Vector3(x, y, 0f), segW * 1.06f, th * 1.02f,
                        1f, 0f, Mathf.Max(0.08f, H * 0.06f), false, i % 2 == 0);
                }
            }
            else if (th > tw * 1.3f)
            {
                int rows = Mathf.Clamp(Mathf.CeilToInt(th / tw * 0.75f), 1, 3);
                float segH = th / rows;
                for (int i = 0; i < rows; i++)
                {
                    float y = cy - th * 0.5f + segH * (i + 0.5f);
                    float x = cx + (float)(rng.NextDouble() - 0.5) * W * 0.02f;
                    AddFittedLayer(coverSprite, layer, order0 + 6 + i, new Vector3(x, y, 0f), tw * 1.04f, segH * 1.08f,
                        1f, 0f, Mathf.Max(0.08f, H * 0.06f), false, i % 2 == 0);
                }
            }
            else
            {
                AddFittedLayer(coverSprite, layer, order0 + 6, new Vector3(cx, cy, 0f), tw, th,
                    1f, 0f, Mathf.Max(0.08f, H * 0.06f), false, false);
            }
        }
        if (baseSprite != null)
        {
            float baseW = W * 0.56f;
            float baseH = Mathf.Min(H * 0.46f, Mathf.Max(0.32f, W * 0.5f));
            float off = W * 0.21f;
            float by = visibleBounds.min.y + baseH * 0.38f;
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                float jit = (float)(rng.NextDouble() - 0.5) * baseH * 0.05f;
                AddFittedLayer(baseSprite, layer, order0 + 3 + i, new Vector3(cx + sx * off, by + jit, 0f), baseW, baseH,
                    0.95f, 0.38f, Mathf.Max(0.05f, H * 0.05f), true, sx < 0f);
            }
        }
    }

    private void AccumulateCover(Vector3 pos, float w, float h)
    {
        Bounds cb = new Bounds(pos, new Vector3(w * 1.02f, h * 1.02f, 0f));
        coverBounds.Encapsulate(cb);
    }

    private void SpawnPuffs(ER3Building b)
    {
        SpriteRenderer main = inst.GetComponent<SpriteRenderer>();
        int layer = main != null ? main.sortingLayerID : SortingLayer.NameToID("Building");
        int baseOrder = main != null ? main.sortingOrder + 12 : 1012;

        float cx = inst.transform.position.x, cy = inst.transform.position.y;
        float halfW = 0.5f, halfH = 0.5f;
        float groundY = cy;
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid != null && b != null)
        {
            Vector3 a = grid.GetWorldPosition(b.x, b.y);
            Vector3 c = grid.GetWorldPosition(b.x + b.w, b.y);
            Vector3 d = grid.GetWorldPosition(b.x + b.w, b.y + b.h);
            Vector3 e = grid.GetWorldPosition(b.x, b.y + b.h);
            float minX = Mathf.Min(Mathf.Min(a.x, c.x), Mathf.Min(d.x, e.x));
            float maxX = Mathf.Max(Mathf.Max(a.x, c.x), Mathf.Max(d.x, e.x));
            float minY = Mathf.Min(Mathf.Min(a.y, c.y), Mathf.Min(d.y, e.y));
            float maxY = Mathf.Max(Mathf.Max(a.y, c.y), Mathf.Max(d.y, e.y));
            cx = (minX + maxX) * 0.5f;
            groundY = minY;
            halfW = Mathf.Max(0.2f, (maxX - minX) * 0.5f);
            halfH = Mathf.Max(0.2f, (maxY - minY) * 0.5f);
        }
        Bounds body = visibleBounds;
        if (body.size.x > 0.05f && body.size.y > 0.05f)
        {
            cx = body.center.x;
            halfW = body.size.x * 0.5f;
            halfH = body.size.y * 0.5f;
            groundY = body.min.y;
        }
        float bodyBottom = groundY;
        float bodyH = Mathf.Max(halfH * 2f, 0.25f);
        float coverW = halfW * 2f;
        float coverSide = Mathf.Max(coverW, bodyH);
        float puffBase = Mathf.Clamp(Mathf.Min(coverW, bodyH) * 0.55f, 0.2f, 0.78f);

        Sprite puffSp = PuffSprite();
        int n = PuffCount;
        for (int i = 0; i < n; i++)
        {
            float diameter = Random.Range(0.85f, 1.35f) * puffBase;
            Vector3 pos = new Vector3(
                cx + Random.Range(-0.38f, 0.38f) * coverW,
                Mathf.Lerp(bodyBottom + bodyH * 0.08f, bodyBottom + bodyH * 0.92f, Random.value),
                0f);
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector3 vel = new Vector3(Mathf.Cos(ang) * 0.10f, Mathf.Abs(Mathf.Sin(ang)) * 0.12f + 0.12f, 0f) * (puffBase * 0.8f);
            Color col = (i % 2 == 0) ? new Color(0.973f, 0.949f, 0.902f) : new Color(0.878f, 0.859f, 0.816f);
            var go = new GameObject("Puff");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * (diameter * 0.9f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = puffSp;
            sr.sortingLayerID = layer;
            sr.sortingOrder = baseOrder + (i % 6);
            Color c = col;
            c.a = 0f;
            sr.color = c;
            puffs.Add(new Puff
            {
                tr = go.transform, sr = sr, vel = vel,
                startAt = Random.Range(0f, 0.05f),
                life = Random.Range(0.50f, 0.66f),
                diameter = diameter,
                baseA = Random.Range(0.72f, 0.95f),
                col = col,
            });
        }
    }

    private static Sprite PuffSprite()
    {
        if (puffSprite != null) return puffSprite;
        const int size = 64;
        puffTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        puffTex.wrapMode = TextureWrapMode.Clamp;
        puffTex.filterMode = FilterMode.Bilinear;
        puffTex.name = "R1236Puff";
        var px = new Color32[size * size];
        Vector2 c1 = new Vector2(0.46f, 0.48f), c2 = new Vector2(0.58f, 0.56f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size, ny = (y + 0.5f) / size;
                float d1 = Vector2.Distance(new Vector2(nx, ny), c1) / 0.42f;
                float d2 = Vector2.Distance(new Vector2(nx, ny), c2) / 0.36f;
                float a1 = Mathf.Clamp01(1f - d1); a1 = a1 * a1 * (3f - 2f * a1);
                float a2 = Mathf.Clamp01(1f - d2); a2 = a2 * a2 * (3f - 2f * a2);
                float a = Mathf.Clamp01(Mathf.Max(a1, a2 * 0.75f));
                a *= 0.8f + 0.2f * Mathf.Sin(Mathf.Atan2(ny - 0.5f, nx - 0.5f) * 3f + 1.3f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
        }
        puffTex.SetPixels32(px);
        puffTex.Apply(false, false);
        puffSprite = Sprite.Create(puffTex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return puffSprite;
    }
}
