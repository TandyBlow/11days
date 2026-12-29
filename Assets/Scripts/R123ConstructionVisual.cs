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

    private static int StageCountFor(ER3Building b)
    {
        if (b.build_stages > 0) return b.build_stages;
        if (b.w * b.h <= 16) return 2;
        if (b.w * b.h <= 24) return 3;
        if (b.w * b.h <= 36) return 4;
        return 5;
    }

    public static bool IsStaged(BuildingInstance inst, ER3Building b)
    {
        return inst != null && b != null && b.d != null && b.state == 0 && !b.is_road
            && (b.d.cat == "residence" || b.d.cat == "commerce")
            && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
            && EconomyR3Runtime.Instance.engine.manual;
    }

    public static void Set(BuildingInstance inst, ER3Building b)
    {
        if (inst == null || b == null || b.d == null) return;
        LoadConfigs();
        Transform child = inst.transform.Find(ChildName);
        var main = inst.GetComponent<SpriteRenderer>();
        bool staged = IsStaged(inst, b);
        if (!staged)
        {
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
        bool generic = false;
        int stages = StageCountFor(b);
        if (entry != null && entry.stages != null && entry.stages.Length > 0)
        {
            int idx = Mathf.Clamp(b.build_stage, 0, entry.stages.Length - 1);
            StageCfg st = entry.stages[idx];
            sprite = st != null ? LoadSprite(st.sprite) : null;
            if (sprite != null && st != null)
            {
                ax = st.anchorX; ay = st.anchorY; sc = st.scale;
            }
        }
        if (sprite == null)
        {
            generic = true;
            int n = Mathf.Max(1, stages);
            int gi = n <= 1 ? 5 : Mathf.Clamp(1 + Mathf.RoundToInt((float)b.build_stage * 4f / (n - 1)), 1, 5);
            sprite = LoadSprite("R123/Construction/generic_s" + gi);
            ax = 0.5f; ay = 0.12f;
            sc = Mathf.Max(0.6f, (b.w + b.h) * 0.2f);
        }
        if (sprite == null)
        {
            if (child != null) child.gameObject.SetActive(false);
            if (main != null && !main.enabled) main.enabled = true;
            return;
        }

        if (child == null)
        {
            var go = new GameObject(ChildName);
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
        if (generic)
        {
            // 通用道具落在占地菱形中心（根节点局部空间，根缩放 0.2）
            float gx = b.w * 0.5f, gy = b.h * 0.5f;
            targetLocal = new Vector3((gx - gy) * 0.70710678f, (gx + gy) * 0.35355339f, 0f);
        }
        else if (main != null && main.transform != inst.transform)
        {
            targetLocal = inst.transform.InverseTransformPoint(main.transform.position);
        }
        child.localPosition = targetLocal - anchorLocal;
        child.localScale = new Vector3(sc, sc, 1f);
        if (main != null && main.enabled) main.enabled = false;
    }

    public static void ResetCache()
    {
        loaded = false;
        spriteCache.Clear();
    }
}
