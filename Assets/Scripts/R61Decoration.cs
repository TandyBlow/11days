// R61Decoration.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>R61 装饰：朝向/切轴、栅栏石墙 16 掩码拼接、街灯夜光与分层动画接口。</summary>
public class R61Decoration : MonoBehaviour
{
    public string spritePrefix;
    public string groupCn = "花园";
    public int kind;            // 0 普通 / 1 栅栏 / 2 石墙 / 3 街灯 / 4 分层动画
    public bool swapFootprint;  // 长方形 R 切轴
    public bool autotile;       // 07/16 邻接拼接
    public bool lamp;           // 14 双头街灯
    public bool layeredAnim;    // 18/20/30/32 先静态
    public float[] lampHeads = new float[0]; // 本地坐标 x,y 成对

    public static readonly List<R61Decoration> All = new List<R61Decoration>();
    private static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();
    private static Material additiveMat;

    private SpriteRenderer sr;
    private int state;
    private string currentSprite;
    private SpriteRenderer[] halos;
    private SpriteRenderer pool;
    private float phase, phaseSpeed;
    private bool lampBuilt;
    private R61LayerAnimator animator;

    public int State => state;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (layeredAnim && animator == null) animator = GetComponent<R61LayerAnimator>();
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
        if (autotile || lamp) R61DecorationDirector.Ensure();
        if (lamp) BuildLamp();
        if (autotile) RefreshAutotile();
        else ApplyNormal();
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    public void ApplyState(int s)
    {
        state = ((s % 2) + 2) % 2;
        if (autotile) RefreshAutotile();
        else ApplyNormal();
    }

    private static Sprite Load(string name)
    {
        Sprite sp;
        if (spriteCache.TryGetValue(name, out sp)) return sp;
        sp = Resources.Load<Sprite>("R61/Sprites/" + name);
        if (sp != null) spriteCache[name] = sp;
        return sp;
    }

    private void ApplyNormal()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr == null || string.IsNullOrEmpty(spritePrefix)) return;
        string name = swapFootprint ? spritePrefix + "_o" + state : spritePrefix + "_o0";
        if (name == currentSprite) return;
        Sprite sp = Load(name);
        if (sp == null) return;
        sr.sprite = sp;
        currentSprite = name;
        if (layeredAnim && animator != null) animator.OnVisualChanged();
    }

    private void RefreshAutotile()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr == null || string.IsNullOrEmpty(spritePrefix)) return;
        int mask = ComputeMask();
        string name = mask == 0
            ? (state == 1 ? spritePrefix + "_m0_y" : spritePrefix + "_m0")
            : spritePrefix + "_m" + mask;
        if (name == currentSprite) return;
        Sprite sp = Load(name);
        if (sp == null) return;
        sr.sprite = sp;
        currentSprite = name;
    }

    private static bool IsPlaced(R61Decoration d)
    {
        if (d == null) return false;
        BuildingInstance bi = d.GetComponent<BuildingInstance>();
        return bi != null && bi.GetBuildingData() != null;
    }

    private int ComputeMask()
    {
        if (!IsPlaced(this)) return 0;
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null) return 0;
        grid.GetXY(transform.position, out int x, out int y);
        int mask = 0;
        if (HasTileAt(grid, x + 1, y)) mask |= 1;
        if (HasTileAt(grid, x, y + 1)) mask |= 2;
        if (HasTileAt(grid, x - 1, y)) mask |= 4;
        if (HasTileAt(grid, x, y - 1)) mask |= 8;
        return mask;
    }

    private bool HasTileAt(GridSystem grid, int x, int y)
    {
        for (int i = 0; i < All.Count; i++)
        {
            R61Decoration d = All[i];
            if (d == null || d == this || !d.autotile || d.spritePrefix != spritePrefix || !IsPlaced(d)) continue;
            grid.GetXY(d.transform.position, out int dx, out int dy);
            if (dx == x && dy == y) return true;
        }
        return false;
    }

    private void BuildLamp()
    {
        if (lampBuilt || lampHeads == null || lampHeads.Length < 2) return;
        lampBuilt = true;
        Material warmMat = R54RoadStyle.DefaultSpriteMaterial;
        if (additiveMat == null)
        {
            Shader sh = Resources.Load<Shader>("Shaders/R41AdditiveGlow");
            if (sh != null) additiveMat = new Material(sh) { name = "R61LampHalo", hideFlags = HideFlags.HideAndDontSave };
        }
        Material glowMat = additiveMat != null ? additiveMat : warmMat;
        Sprite glow = Resources.Load<Sprite>("R55/FountainFx/soft_glow");
        Sprite poolSprite = Resources.Load<Sprite>("R55/FountainFx/lamp_light_pool");
        float h = Mathf.Abs(transform.position.x * 12.9898f + transform.position.y * 78.233f);
        phase = (h - Mathf.Floor(h)) * Mathf.PI * 2f;
        phaseSpeed = 1.0f + 0.35f * ((h * 7.31f) % 1f);
        int n = lampHeads.Length / 2;
        halos = new SpriteRenderer[n];
        float glowUnit = glow != null ? Mathf.Max(0.01f, glow.bounds.size.x) : 1f;
        float haloLocal = 0.72f / (glowUnit * 0.2f);
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("LampHalo" + i);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(lampHeads[i * 2], lampHeads[i * 2 + 1], 0f);
            go.transform.localScale = new Vector3(haloLocal, haloLocal * 0.92f, 1f);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = glow;
            r.sharedMaterial = glowMat;
            r.sortingLayerID = sr != null ? sr.sortingLayerID : 0;
            r.sortingOrder = (sr != null ? sr.sortingOrder : 0) + 1;
            r.enabled = false;
            halos[i] = r;
        }
        if (poolSprite != null)
        {
            var pgo = new GameObject("LampPool");
            pgo.transform.SetParent(transform, false);
            pgo.transform.localPosition = new Vector3(0.05f, -0.1f, 0f);
            var r = pgo.AddComponent<SpriteRenderer>();
            r.sprite = poolSprite;
            r.sharedMaterial = warmMat;
            r.sortingLayerID = sr != null ? sr.sortingLayerID : 0;
            r.sortingOrder = R55StreetLamp.PoolOrder;
            float uw = Mathf.Max(0.01f, poolSprite.bounds.size.x);
            float uh = Mathf.Max(0.01f, poolSprite.bounds.size.y);
            pgo.transform.localScale = new Vector3(1.55f / (uw * 0.2f), 0.85f / (uh * 0.2f), 1f);
            pool = r;
        }
        UpdateLamp();
    }

    public void UpdateLamp()
    {
        if (!lampBuilt) return;
        float t = R55DayNight.Progress;
        float stagger = 0.018f * Mathf.Sin(phase);
        float n = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f + stagger, 0.82f + stagger, t));
        float breathe = 1f + 0.035f * Mathf.Sin(Time.unscaledTime * phaseSpeed * 1.3f + phase)
                           + 0.018f * Mathf.Sin(Time.unscaledTime * phaseSpeed * 2.9f + phase * 1.7f);
        float lit = n * breathe;
        if (halos != null)
        {
            for (int i = 0; i < halos.Length; i++)
            {
                if (halos[i] == null) continue;
                halos[i].enabled = lit > 0.01f;
                halos[i].color = new Color(1f, 0.55f, 0.16f, Mathf.Clamp01(lit * 0.55f));
                if (sr != null) halos[i].sortingOrder = sr.sortingOrder + 1;
            }
        }
        if (pool != null)
        {
            pool.enabled = lit > 0.01f;
            pool.color = new Color(1f, 0.55f, 0.15f, Mathf.Clamp01(lit * 0.72f));
        }
    }

    public R61LayerAnimator Animator => animator;
}

/// <summary>统一轮询同类装饰邻接掩码与街灯昼夜光，避免侵入 BuildManager 各条增删路径。</summary>
public class R61DecorationDirector : MonoBehaviour
{
    private float nextTileCheck;
    private float nextLampCheck;

    public static void Ensure()
    {
        if (FindObjectOfType<R61DecorationDirector>() != null) return;
        var go = new GameObject("[R61DecorationDirector]");
        DontDestroyOnLoad(go);
        go.AddComponent<R61DecorationDirector>();
    }

    private void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (now >= nextLampCheck)
        {
            nextLampCheck = now + 0.05f;
            for (int i = 0; i < R61Decoration.All.Count; i++)
            {
                R61Decoration d = R61Decoration.All[i];
                if (d != null && d.lamp) d.UpdateLamp();
            }
        }
        if (now < nextTileCheck) return;
        nextTileCheck = now + 0.12f;
        for (int i = 0; i < R61Decoration.All.Count; i++)
        {
            R61Decoration d = R61Decoration.All[i];
            if (d == null || !d.autotile) continue;
            d.ApplyState(d.State);
        }
    }
}
