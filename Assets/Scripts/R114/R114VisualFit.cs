// R114VisualFit.cs
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>R114 建筑视觉对齐：逻辑占地不变，按配置等比缩放并平移贴图锚点。</summary>
[DefaultExecutionOrder(2000)]
public class R114VisualFit : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public string id;
        public string name;
        public string category;
        public string kind;
        public string status;
        public string note;
        public int logicalW, logicalH, rawW, rawH;
        public float scale = 1f, dx, dy;
        public int logicalW1, logicalH1, rawW1, rawH1;
        public float scale1 = 1f, dx1, dy1;
    }

    [Serializable]
    public class Config
    {
        public int schema;
        public string note;
        public Entry[] entries;
    }

    private const string ConfigPath = "R114/visual_fit";
    private static Dictionary<string, Entry> byId;
    private static List<Entry> ordered;
    private static bool loaded;
    private static int fitOffCache = -1;

    public static bool FitDisabled
    {
        get
        {
            if (fitOffCache < 0)
            {
                fitOffCache = 0;
                try
                {
                    foreach (string a in Environment.GetCommandLineArgs())
                        if (string.Equals(a, "-r114fitoff", StringComparison.OrdinalIgnoreCase)) { fitOffCache = 1; break; }
                }
                catch { }
            }
            return fitOffCache == 1;
        }
    }

    private BuildingData dataOverride;
    private SpriteRenderer sr;
    private BoxCollider box;
    private Transform bubble;
    private Vector3 baseBubblePos;
    private Vector3 baseBoxCenter;
    private Vector3 baseBoxSize;
    private bool baseCaptured;

    private Sprite rawSprite;
    private Sprite fittedSprite;
    private int lastOrient = -1;
    private bool appliedNonIdentity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = false;
        byId = null;
        ordered = null;
        fitOffCache = -1;
    }

    public static List<Entry> AllEntries()
    {
        EnsureLoaded();
        return ordered ?? new List<Entry>();
    }

    public static R114VisualFit Ensure(GameObject go, BuildingData data)
    {
        if (go == null) return null;
        R114VisualFit fit = go.GetComponent<R114VisualFit>();
        if (fit == null) fit = go.AddComponent<R114VisualFit>();
        if (data != null) fit.dataOverride = data;
        fit.CaptureBase();
        return fit;
    }

    private void CaptureBase()
    {
        if (baseCaptured) return;
        baseCaptured = true;
        sr = GetComponent<SpriteRenderer>();
        box = GetComponent<BoxCollider>();
        bubble = transform.Find("InteractionBubble");
        if (box != null)
        {
            baseBoxCenter = box.center;
            baseBoxSize = box.size;
        }
        if (bubble != null) baseBubblePos = bubble.localPosition;
    }

    private BuildingData Data
    {
        get
        {
            if (dataOverride != null) return dataOverride;
            BuildingInstance bi = GetComponent<BuildingInstance>();
            return bi != null ? bi.GetBuildingData() : null;
        }
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        byId = new Dictionary<string, Entry>();
        ordered = new List<Entry>();
        TextAsset ta = Resources.Load<TextAsset>(ConfigPath);
        if (ta == null)
        {
            Debug.LogWarning("[R114] missing " + ConfigPath);
            return;
        }
        Config cfg = JsonUtility.FromJson<Config>(ta.text);
        if (cfg == null || cfg.entries == null) return;
        foreach (Entry e in cfg.entries)
            if (e != null && !string.IsNullOrEmpty(e.id))
            {
                byId[e.id] = e;
                ordered.Add(e);
            }
    }

    public static Entry TryEntry(string name)
    {
        EnsureLoaded();
        if (byId == null || string.IsNullOrEmpty(name)) return null;
        Entry e;
        if (byId.TryGetValue(name, out e)) return e;
        string id = WatercolorBuildingMap.BaseId(name);
        if (byId.TryGetValue(id, out e)) return e;
        // Day10 Art01 复合 ID：r56_<base>_v<variant>、r53_courtyard_house
        if (id == "r53_courtyard_house" && byId.TryGetValue("courtyard_house", out e)) return e;
        if (id.StartsWith("r56_", StringComparison.Ordinal))
        {
            int v = id.LastIndexOf("_v", StringComparison.Ordinal);
            if (v > 4)
            {
                string mid = id.Substring(4, v - 4);
                if (byId.TryGetValue(mid, out e)) return e;
            }
        }
        return null;
    }

    public static bool IsIdentity(Entry e, int orient)
    {
        if (e == null) return true;
        float s = orient == 1 ? e.scale1 : e.scale;
        float dx = orient == 1 ? e.dx1 : e.dx;
        float dy = orient == 1 ? e.dy1 : e.dy;
        return Mathf.Abs(s - 1f) < 1e-6f && Mathf.Abs(dx) < 1e-6f && Mathf.Abs(dy) < 1e-6f;
    }

    public static Sprite FitSprite(Sprite src, string name, int orient, float rootScale)
    {
        if (src == null || FitDisabled) return src;
        Entry e = TryEntry(name);
        if (e == null) return src;
        float s = orient == 1 ? e.scale1 : e.scale;
        float dx = orient == 1 ? e.dx1 : e.dx;
        float dy = orient == 1 ? e.dy1 : e.dy;
        if (Mathf.Abs(s - 1f) < 1e-6f && Mathf.Abs(dx) < 1e-6f && Mathf.Abs(dy) < 1e-6f) return src;
        float ppu = src.pixelsPerUnit;
        if (ppu <= 0f) return src;
        float r = Mathf.Max(0.0001f, rootScale);
        Vector2 rectSize = src.rect.size;
        Vector2 origNorm = new Vector2(src.pivot.x / rectSize.x, src.pivot.y / rectSize.y);
        float pxPerWorld = ppu / r;
        Vector2 shiftPx = new Vector2(dx, dy) * (pxPerWorld / s);
        Vector2 pivotPx = new Vector2(origNorm.x * rectSize.x - shiftPx.x, origNorm.y * rectSize.y - shiftPx.y);
        Vector2 pivotNorm = new Vector2(pivotPx.x / rectSize.x, pivotPx.y / rectSize.y);
        Sprite fitted = Sprite.Create(src.texture, src.rect, pivotNorm, ppu / s, 0, SpriteMeshType.FullRect);
        fitted.name = src.name + "_r114";
        return fitted;
    }

    // 阴影按逻辑占地绘制；视觉对齐不再沿用原画多出/缩小的旧尺寸。
    public static void ShadowFootprint(BuildingData data, out int w, out int h)
    {
        w = data != null ? Mathf.Max(1, data.width) : 1;
        h = data != null ? Mathf.Max(1, data.height) : 1;
    }

    private bool TryGetState(BuildingData data, out string id, out int orient)
    {
        id = data != null ? data.name : null;
        orient = 0;
        if (string.IsNullOrEmpty(id)) return false;
        R56Storefront store = GetComponent<R56Storefront>();
        if (store != null) orient = store.State & 1;
        else
        {
            R55Orientable orientable = GetComponent<R55Orientable>();
            if (orientable != null) orient = orientable.State & 1;
        }
        return true;
    }

    private void LateUpdate()
    {
        ApplyNow();
    }

    public void ApplyNow()
    {
        if (!baseCaptured) CaptureBase();
        BuildingData data = Data;
        if (sr == null || data == null) return;
        string id;
        int orient;
        if (!TryGetState(data, out id, out orient)) return;
        Entry e = TryEntry(id);
        bool identity = FitDisabled || IsIdentity(e, orient);
        if (identity)
        {
            if (appliedNonIdentity)
            {
                if (sr.sprite == fittedSprite && rawSprite != null) sr.sprite = rawSprite;
                RestoreRaw(data, orient);
                appliedNonIdentity = false;
            }
            rawSprite = sr.sprite;
            fittedSprite = sr.sprite;
            return;
        }
        if (sr.sprite == null) return;
        float s = orient == 1 ? e.scale1 : e.scale;
        float dx = orient == 1 ? e.dx1 : e.dx;
        float dy = orient == 1 ? e.dy1 : e.dy;
        float rootScale = Mathf.Abs(transform.lossyScale.x);
        if (rootScale < 0.00001f) rootScale = Mathf.Abs(transform.localScale.x);
        if (rawSprite != null && sr.sprite == rawSprite && orient == lastOrient && fittedSprite != null)
        {
            sr.sprite = fittedSprite;
            ApplyAux(data, e, orient, s, dx, dy, rootScale);
            return;
        }
        Sprite raw = sr.sprite;
        if (raw == fittedSprite && rawSprite != null) raw = rawSprite;
        if (rawSprite != null && raw == rawSprite && orient == lastOrient && fittedSprite != null)
        {
            sr.sprite = fittedSprite;
            ApplyAux(data, e, orient, s, dx, dy, rootScale);
            return;
        }
        Sprite oldFitted = fittedSprite;
        bool ownedOld = appliedNonIdentity && oldFitted != null && oldFitted != rawSprite;
        Sprite fitted = FitSprite(raw, id, orient, rootScale);
        if (ownedOld && oldFitted != fitted)
        {
            if (Application.isPlaying) Destroy(oldFitted);
            else DestroyImmediate(oldFitted);
        }
        rawSprite = raw;
        fittedSprite = fitted;
        lastOrient = orient;
        sr.sprite = fitted;
        appliedNonIdentity = true;
        ApplyAux(data, e, orient, s, dx, dy, rootScale);
    }

    private void ApplyAux(BuildingData data, Entry e, int orient, float s, float dx, float dy, float rootScale)
    {
        float r = Mathf.Max(0.0001f, rootScale);
        Vector3 localOffset = new Vector3(dx / r, dy / r, 0f);
        R56Storefront store = GetComponent<R56Storefront>();
        bool storeFields = store != null && (store.r59Mode || store.r60Mode || store.r61Mode);
        if (box != null)
        {
            Vector3 rawCenter = baseBoxCenter;
            Vector3 rawSize = baseBoxSize;
            if (storeFields)
            {
                rawCenter = orient == 0 ? store.colliderCenter0 : store.colliderCenter1;
                rawSize = orient == 0 ? store.colliderSize0 : store.colliderSize1;
            }
            box.center = new Vector3(s * rawCenter.x + localOffset.x, s * rawCenter.y + localOffset.y, rawCenter.z);
            box.size = new Vector3(s * rawSize.x, s * rawSize.y, rawSize.z);
        }
        if (bubble != null)
        {
            Vector3 rawBubble = baseBubblePos;
            if (storeFields)
                rawBubble.y = orient == 0 ? store.bubbleY0 : store.bubbleY1;
            bubble.localPosition = new Vector3(s * rawBubble.x + localOffset.x, s * rawBubble.y + localOffset.y, rawBubble.z);
        }
        // R55 路灯、喷泉等子节点只存在于对齐项，非恒等项不挂这些视觉组件。
    }

    private void RestoreRaw(BuildingData data, int orient)
    {
        if (box != null)
        {
            box.center = baseBoxCenter;
            box.size = baseBoxSize;
        }
        if (bubble != null)
        {
            R56Storefront store = GetComponent<R56Storefront>();
            Vector3 p = baseBubblePos;
            if (store != null && (store.r59Mode || store.r60Mode || store.r61Mode))
                p.y = orient == 0 ? store.bubbleY0 : store.bubbleY1;
            bubble.localPosition = p;
        }
        rawSprite = sr.sprite;
        fittedSprite = sr.sprite;
    }
}
