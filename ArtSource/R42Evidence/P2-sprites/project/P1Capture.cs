// P1: build the restored island + roads + fountain + four buildings and capture A/B at three daytimes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class P1Capture : MonoBehaviour
{
    private static string outDir;
    private static string variants = "AB";
    private static bool debugShadows;
    private static bool useSprites;
    private static float camSize = 7.5f;

    private Camera cam;
    private Material litMat, unlitMat;
    private Sprite glowSprite, shadowSprite, flameSprite, beamSprite;
    private readonly List<SpriteRenderer> ground = new List<SpriteRenderer>();
    private readonly List<Color> groundBase = new List<Color>();
    private readonly List<SpriteRenderer> litSprites = new List<SpriteRenderer>();
    private readonly List<Light2D> lights = new List<Light2D>();
    private readonly List<Light2D> windowLights = new List<Light2D>();
    private readonly List<SpriteRenderer> windowGlows = new List<SpriteRenderer>();
    private readonly List<ShadowBlob> shadows = new List<ShadowBlob>();
    private P2List p2data;
    private readonly Dictionary<SpriteRenderer, Material> p2Mats = new Dictionary<SpriteRenderer, Material>();
    private Sprite flagSprite, smokeSprite;
    private Light2D global, sun;
    private SpriteRenderer flame, islandRenderer;
    private float progress = 0.25f;
    private bool variantB;
    private Vector3 town = new Vector3(2.92f, 0.69f, 0f);

    private class ShadowBlob
    {
        public SpriteRenderer sr;
        public Vector3 basePos;
        public float width;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        Debug.Log("[P1] boot args=" + string.Join("|", args));
        int i = Array.IndexOf(args, "-p1out");
        if (i < 0 || i + 1 >= args.Length) return;
        outDir = args[i + 1];
        int v = Array.IndexOf(args, "-p1variants");
        if (v >= 0 && v + 1 < args.Length) variants = args[v + 1];
        debugShadows = Array.IndexOf(args, "-p1debug") >= 0;
        useSprites = Array.IndexOf(args, "-p1sprites") >= 0;
        int cs = Array.IndexOf(args, "-p1size");
        if (cs >= 0 && cs + 1 < args.Length && float.TryParse(args[cs + 1], out float size) && size > 0f)
            camSize = size;
        Debug.Log("[P1] outDir=" + outDir + " variants=" + variants);
        var go = new GameObject("[P1Capture]");
        DontDestroyOnLoad(go);
        go.AddComponent<P1Capture>();
    }

    private IEnumerator Start()
    {
        Debug.Log("[P1] start outDir=" + outDir);
        if (string.IsNullOrEmpty(outDir))
        {
            Debug.LogError("[P1] missing -p1out");
            Application.Quit(2);
            yield break;
        }
        Directory.CreateDirectory(outDir);
        yield return null;
        BuildScene();
        Debug.Log("[P1] scene built");
        yield return null;
        SetupLights();
        ConfigureVariant(false);
        SetDay(0.25f);
        Debug.Log("[P1] lights ready");
        yield return new WaitForSecondsRealtime(1.0f);
        File.WriteAllText(Path.Combine(outDir, "p1_state.txt"),
            "screen=" + Screen.width + "x" + Screen.height +
            " camera=" + cam.transform.position + " ortho=" + cam.orthographicSize + "\n" +
            "pipeline=" + (UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null
                ? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.name : "null") + "\n" +
            "lit=" + litMat.shader.name + " unlit=" + unlitMat.shader.name + "\n" +
            "litSprites=" + litSprites.Count + " lights=" + lights.Count +
            " windowLights=" + windowLights.Count + " shadows=" + shadows.Count + "\n");
        foreach (char v in variants)
        {
            ConfigureVariant(v == 'B');
            foreach (float t in new[] { 0.25f, 0.70f, 0.95f })
            {
                SetDay(t);
                yield return new WaitForSecondsRealtime(0.8f);
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"p1_{v}_{Mathf.RoundToInt(t * 100f)}.png"));
                yield return new WaitForSecondsRealtime(0.8f);
            }
        }
        Application.Quit();
    }

    private void BuildScene()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
        }
        foreach (Camera c in FindObjectsOfType<Camera>()) if (c != cam) c.gameObject.SetActive(false);
        foreach (Light l in FindObjectsOfType<Light>()) l.gameObject.SetActive(false);
        cam.orthographic = true;
        cam.orthographicSize = camSize;
        cam.transform.position = new Vector3(town.x, town.y, -10f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.36f, 0.55f, 0.62f);
        cam.GetUniversalAdditionalCameraData();

        litMat = Resources.Load<Material>("P1/P1Lit");
        unlitMat = Resources.Load<Material>("P1/P1Unlit");
        if (litMat == null)
        {
            var s = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            litMat = new Material(s != null ? s : Shader.Find("Sprites/Default")) { name = "P1LitRuntime" };
        }
        if (unlitMat == null)
        {
            var s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            unlitMat = new Material(s != null ? s : Shader.Find("Sprites/Default")) { name = "P1UnlitRuntime" };
        }
        Debug.Log("[P1] materials lit=" + litMat.shader.name + " unlit=" + unlitMat.shader.name);
        if (useSprites)
        {
            var anchors = Resources.Load<TextAsset>("P1/Sprites/anchors");
            if (anchors != null) p2data = JsonUtility.FromJson<P2List>(anchors.text);
            flagSprite = MakeFlag();
            smokeSprite = MakeRadial("P1Smoke", new Color(0.72f, 0.72f, 0.72f, 1f));
            Debug.Log("[P1] P2 items=" + (p2data != null ? p2data.items.Length : 0));
        }

        glowSprite = MakeRadial("P1Glow", new Color(1f, 0.82f, 0.5f, 1f));
        shadowSprite = MakeRadial("P1Shadow", Color.white);
        beamSprite = MakeBeam("P1Beam");
        flameSprite = Resources.Load<Sprite>("P1/Art/flame");

        Sprite island = Resources.Load<Sprite>("P1/Art/island_hand");
        var islandGo = new GameObject("Island");
        var islandSr = islandGo.AddComponent<SpriteRenderer>();
        islandSr.sprite = island;
        islandSr.sortingOrder = -5000;
        islandGo.transform.position = town;
        AddGround(islandSr);
        islandRenderer = islandSr;
        AddOcean(island);

        for (int i = -5; i <= 5; i++)
            AddRoad(new Vector3(town.x + i * 0.4f, town.y, 0f), Mathf.Abs(i) % 16);
        for (int j = -3; j <= 3; j++)
        {
            if (j == 0) continue;
            AddRoad(new Vector3(town.x, town.y + j * 0.2f, 0f), 8 + Mathf.Abs(j) % 8);
        }

        AddBuilding("Fountain", "P1/Art/Decoration_02", town, 0.13f, null, 0.9f);
        if (useSprites)
        {
            AddP2Building("bungalow", town + new Vector3(-2.4f, 1.4f, 0f));
            AddP2Building("hut", town + new Vector3(2.4f, 1.4f, 0f));
            AddP2Building("shop", town + new Vector3(-2.4f, -1.4f, 0f));
            AddP2Building("tower", town + new Vector3(2.4f, -1.4f, 0f));
        }
        else
        {
            AddBuilding("Bungalow", "P1/Art/Resident_01_final", town + new Vector3(-2.4f, 1.4f, 0f), 0.2f,
                new[] { new Vector2(0.33f, 0.26f), new Vector2(0.64f, 0.26f) }, 0.8f);
            AddBuilding("Hut", "P1/Art/Resident_02_final", town + new Vector3(2.4f, 1.4f, 0f), 0.2f,
                new[] { new Vector2(0.38f, 0.38f), new Vector2(0.73f, 0.35f) }, 0.8f);
            AddBuilding("FishShop", "P1/Art/Shop_4", town + new Vector3(-2.4f, -1.4f, 0f), 0.2f,
                new[] { new Vector2(0.50f, 0.33f) }, 0.8f);
            AddBuilding("Watchtower", "P1/Art/Tower", town + new Vector3(2.4f, -1.4f, 0f), 0.2f,
                null, 0.8f);
        }

        var globalGo = new GameObject("Global Light 2D");
        global = globalGo.AddComponent<Light2D>();
        InitSortingLayers(global);
        global.blendStyleIndex = 0;
        lights.Add(global);

        var sunGo = new GameObject("Sun Beam 2D");
        sun = sunGo.AddComponent<Light2D>();
        InitSortingLayers(sun);
        sun.blendStyleIndex = 1;
        sun.falloffIntensity = 0.85f;
        sun.transform.position = town;
        lights.Add(sun);

        if (!useSprites) AddTowerFire(town + new Vector3(2.4f, -1.4f, 0f));
    }

    private void SetupLights()
    {
        // Light2D registers in OnEnable; type/shape changes before that hit a null manager list.
        global.lightType = Light2D.LightType.Global;
        sun.lightType = Light2D.LightType.Sprite;
        sun.lightCookieSprite = beamSprite;
        sun.transform.localScale = new Vector3(7f, 18f, 1f);
        SetDay(progress);
    }

    private void AddGround(SpriteRenderer sr)
    {
        sr.sharedMaterial = unlitMat;
        ground.Add(sr);
        groundBase.Add(sr.color);
    }

    private void AddOcean(Sprite island)
    {
        Sprite ocean = Resources.Load<Sprite>("P1/Art/Water/ocean_hand_r22");
        if (ocean != null)
        {
            var go = new GameObject("OceanBackdrop");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ocean;
            sr.sortingOrder = -5010;
            go.transform.position = town;
            go.transform.localScale = new Vector3(5f, 4f, 1f);
            sr.sharedMaterial = unlitMat;
            AddGround(sr);
        }
        foreach (var pair in new[]
        {
            ("P1/Art/Water/island_water_shadow_r22", -4995, new Color(1f, 1f, 1f, 0.5f), new Vector3(0.12f, -0.11f, 0f)),
            ("P1/Art/Water/island_foam_r22", -4990, new Color(1f, 1f, 1f, 0.14f), Vector3.zero)
        })
        {
            Sprite s = Resources.Load<Sprite>(pair.Item1);
            if (s == null) continue;
            var go = new GameObject(pair.Item1);
            go.transform.SetParent(GameObject.Find("Island").transform, false);
            go.transform.localPosition = pair.Item4;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.color = pair.Item3;
            sr.sortingOrder = pair.Item2;
            sr.sharedMaterial = unlitMat;
            AddGround(sr);
        }
    }

    private void AddRoad(Vector3 pos, int variant)
    {
        Sprite s = Resources.Load<Sprite>($"P1/Art/Road/road_{variant:00}");
        if (s == null) return;
        var go = new GameObject("Road_" + variant);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * 0.2f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = -4000;
        sr.sharedMaterial = unlitMat;
        var sorter = go.AddComponent<IsometricSorter>();
        sorter.Initialize(true, 100f, 0);
        litSprites.Add(sr);
    }

    private void AddBuilding(string name, string path, Vector3 pos, float scale, Vector2[] anchors, float shadowWidth)
    {
        Sprite s = Resources.Load<Sprite>(path);
        if (s == null)
        {
            Debug.LogWarning("[P1] missing sprite " + path);
            return;
        }
        var go = new GameObject(name);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sharedMaterial = unlitMat;
        var sorter = go.AddComponent<IsometricSorter>();
        sorter.Initialize(true, 100f, 0);
        litSprites.Add(sr);
        AddShadow(pos, shadowWidth);

        if (anchors != null)
        {
            int glowOrder = sr.sortingOrder + 2;
            foreach (Vector2 a in anchors)
            {
                Vector3 p = sr.bounds.min + new Vector3(a.x * sr.bounds.size.x, a.y * sr.bounds.size.y, 0f);
                AddWindowLight(name, p, glowOrder);
            }
        }
    }

    private void AddWindowLight(string name, Vector3 p, int glowOrder)
    {
        var lightGo = new GameObject(name + "_Window");
        lightGo.transform.position = p;
        lightGo.transform.localScale = Vector3.one * 0.32f;
        var light = lightGo.AddComponent<Light2D>();
        InitSortingLayers(light);
        light.blendStyleIndex = 1;
        light.color = new Color(1f, 0.72f, 0.38f);
        light.intensity = 0f;
        light.falloffIntensity = 0.6f;
        light.pointLightOuterRadius = 0.34f;
        light.pointLightInnerRadius = 0f;
        windowLights.Add(light);
        lights.Add(light);

        var glowGo = new GameObject(name + "_Glow");
        glowGo.transform.position = p;
        glowGo.transform.localScale = Vector3.one * 0.26f;
        var glow = glowGo.AddComponent<SpriteRenderer>();
        glow.sprite = glowSprite;
        glow.sortingOrder = glowOrder;
        glow.color = new Color(1f, 0.82f, 0.5f, 0f);
        glow.sharedMaterial = unlitMat;
        windowGlows.Add(glow);
    }

    private P2Item FindP2(string name)
    {
        if (p2data == null || p2data.items == null) return null;
        foreach (var it in p2data.items) if (it.name == name) return it;
        return null;
    }

    private void AddP2Building(string name, Vector3 pos)
    {
        Sprite color = Resources.Load<Sprite>($"P1/Sprites/{name}_color");
        Texture2D normal = Resources.Load<Texture2D>($"P1/Sprites/{name}_normal");
        if (color == null)
        {
            Debug.LogWarning("[P1] missing P2 sprite " + name);
            return;
        }
        var go = new GameObject(name);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = color;
        var mat = new Material(litMat) { name = name + "_lit" };
        if (normal != null)
        {
            mat.SetTexture("_NormalMap", normal);
            mat.EnableKeyword("_NORMALMAP");
        }
        sr.sharedMaterial = mat;
        p2Mats[sr] = mat;
        var sorter = go.AddComponent<IsometricSorter>();
        sorter.Initialize(true, 100f, 0);
        litSprites.Add(sr);

        AddShadow(pos, 0.8f);

        var item = FindP2(name);
        if (item == null) return;
        var pts = item.window_anchors != null && item.window_anchors.Length > 0
            ? item.window_anchors : item.data_window_anchors_px;
        if (pts != null)
            foreach (var a in pts)
            {
                Vector3 p = sr.bounds.min + new Vector3(a.x / 640f * sr.bounds.size.x,
                    (1f - a.y / 752f) * sr.bounds.size.y, 0f);
                AddWindowLight(name, p, sr.sortingOrder + 2);
            }
        if (item.animation_anchors != null)
            foreach (var a in item.animation_anchors)
            {
                Vector3 p = sr.bounds.min + new Vector3(a.x / 640f * sr.bounds.size.x,
                    (1f - a.y / 752f) * sr.bounds.size.y, 0f);
                if (a.name == "Anchor_Flag") AddFlag(p, sr.sortingOrder + 3);
                else if (a.name == "Anchor_Smoke") AddSmoke(p, sr.sortingOrder + 1);
            }
    }

    private void AddFlag(Vector3 p, int order)
    {
        if (flagSprite == null) return;
        var go = new GameObject("TowerFlag");
        go.transform.position = p;
        go.transform.localScale = Vector3.one * 0.55f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = flagSprite;
        sr.sortingOrder = order;
        sr.sharedMaterial = unlitMat;
        sr.color = new Color(0.86f, 0.24f, 0.18f, 0.95f);
        go.AddComponent<P2FlagWave>();
    }

    private void AddSmoke(Vector3 p, int order)
    {
        if (smokeSprite == null) return;
        for (int i = 0; i < 3; i++)
        {
            var go = new GameObject("ChimneySmoke" + i);
            go.transform.position = p + new Vector3((i - 1) * 0.03f, i * 0.04f, 0f);
            go.transform.localScale = Vector3.one * (0.14f + i * 0.03f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = smokeSprite;
            sr.sortingOrder = order;
            sr.sharedMaterial = unlitMat;
            sr.color = new Color(0.55f, 0.55f, 0.55f, 0.18f);
            var smoke = go.AddComponent<P2Smoke>();
            smoke.index = i;
        }
    }

    private void AddShadow(Vector3 basePos, float width)
    {
        var go = new GameObject("Shadow");
        go.transform.position = basePos + new Vector3(0f, 0.01f, 0f);
        go.transform.localScale = new Vector3(width, 0.45f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shadowSprite;
        sr.sortingOrder = -3500;
        sr.sharedMaterial = unlitMat;
        sr.color = new Color(0.18f, 0.16f, 0.12f, 0.30f);
        shadows.Add(new ShadowBlob { sr = sr, basePos = basePos, width = width });
    }

    private void AddTowerFire(Vector3 basePos)
    {
        var lightGo = new GameObject("TowerFire");
        lightGo.transform.position = basePos + new Vector3(0.05f, 1.15f, 0f);
        lightGo.transform.localScale = Vector3.one * 0.55f;
        var light = lightGo.AddComponent<Light2D>();
        InitSortingLayers(light);
        light.blendStyleIndex = 1;
        light.color = new Color(1f, 0.52f, 0.18f);
        light.intensity = 0f;
        light.pointLightOuterRadius = 0.6f;
        light.pointLightInnerRadius = 0f;
        windowLights.Add(light);
        lights.Add(light);

        if (flameSprite == null) return;
        var go = new GameObject("TowerFlame");
        go.transform.position = basePos + new Vector3(0.05f, 1.12f, 0f);
        go.transform.localScale = Vector3.one * 0.28f;
        flame = go.AddComponent<SpriteRenderer>();
        flame.sprite = flameSprite;
        flame.sortingOrder = 4000;
        flame.color = new Color(1f, 0.9f, 0.7f, 0f);
        flame.sharedMaterial = unlitMat;
    }

    private void ConfigureVariant(bool b)
    {
        variantB = b;
        foreach (var sr in litSprites)
        {
            if (sr == null) continue;
            if (p2Mats.TryGetValue(sr, out var mat)) sr.sharedMaterial = b ? mat : unlitMat;
            else sr.sharedMaterial = b ? litMat : unlitMat;
        }
        if (islandRenderer != null) islandRenderer.sharedMaterial = b ? litMat : unlitMat;
        foreach (var l in lights)
            if (l != null) l.gameObject.SetActive(b);
        foreach (var g in windowGlows)
            if (g != null) g.gameObject.SetActive(!b);
        if (flame != null) flame.gameObject.SetActive(true);
        SetDay(progress);
    }

    private void SetDay(float t)
    {
        progress = t;
        float night = Smooth(0.68f, 0.86f, t);
        float dawn = 1f - Smooth(0.04f, 0.20f, t);
        float warm = Smooth(0.52f, 0.68f, t) * (1f - Smooth(0.70f, 0.86f, t));
        Color tint = Color.Lerp(Color.white, new Color(0.80f, 0.87f, 1.05f), night);
        tint = Color.Lerp(tint, new Color(1f, 0.78f, 0.58f), warm * 0.55f);
        tint = Color.Lerp(tint, new Color(0.90f, 0.80f, 0.74f), dawn * 0.35f);
        Color aTint = Color.Lerp(Color.white, new Color(0.55f, 0.63f, 0.88f), night);
        aTint = Color.Lerp(aTint, new Color(1f, 0.78f, 0.58f), warm * 0.55f);
        aTint = Color.Lerp(aTint, new Color(0.90f, 0.80f, 0.74f), dawn * 0.35f);
        Color useTint = variantB ? tint : aTint;

        for (int i = 0; i < ground.Count; i++)
        {
            if (ground[i] == null) continue;
            bool isIsland = ground[i] == islandRenderer;
            ground[i].color = groundBase[i] * (variantB && isIsland ? Color.white : useTint);
        }
        foreach (var sr in litSprites)
            if (sr != null) sr.color = variantB ? Color.white : aTint;

        float glow = Smooth(0.62f, 0.82f, t);
        if (variantB)
        {
            global.color = Color.Lerp(new Color(0.56f, 0.62f, 0.84f), Color.white, 1f - night);
            global.color = Color.Lerp(global.color, new Color(1f, 0.82f, 0.62f), warm * 0.5f);
            global.intensity = Mathf.Lerp(0.72f, 1f, 1f - night) * (1f - 0.18f * warm);

            sun.color = Color.Lerp(new Color(1f, 0.95f, 0.84f), new Color(1f, 0.64f, 0.36f), warm);
            sun.intensity = (1f - night) * (0.28f + 0.13f * warm);
            sun.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-30f, 210f, t));
            sun.gameObject.SetActive(sun.intensity > 0.001f);

            float flicker = 1f + Mathf.PerlinNoise(Time.unscaledTime * 3.1f, 0.5f) * 0.25f;
            for (int i = 0; i < windowLights.Count; i++)
            {
                bool fire = i == windowLights.Count - 1;
                windowLights[i].intensity = glow * (fire ? 1.15f * flicker : 0.75f);
            }
            Debug.Log($"[P1] t={t:F2} night={night:F2} warm={warm:F2} sun={sun.intensity:F2} global={global.intensity:F2} glow={glow:F2}");
            if (flame != null)
            {
                flame.color = new Color(1f, 0.9f, 0.7f, glow * 0.95f);
                float fs = 0.24f + 0.05f * Mathf.PerlinNoise(Time.unscaledTime * 2.7f, 0.2f);
                flame.transform.localScale = Vector3.one * fs;
            }
        }
        else
        {
            foreach (var g in windowGlows)
                if (g != null) g.color = new Color(1f, 0.82f, 0.5f, glow * 0.9f);
            if (flame != null) flame.color = new Color(1f, 0.9f, 0.7f, glow * 0.95f);
        }

        foreach (var s in shadows)
        {
            float length = variantB ? 0.55f + (1f - night) * 1.0f + warm * 0.4f : 0.45f;
            float angle = variantB ? Mathf.Lerp(150f, 390f, t) : 0f;
            float rad = angle * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            s.sr.transform.position = s.basePos + dir * (length * 0.5f) + new Vector3(0f, 0.01f, 0f);
            s.sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            s.sr.transform.localScale = new Vector3(s.width, length, 1f);
            s.sr.color = debugShadows
                ? new Color(1f, 0f, 0f, 0.9f)
                : new Color(0.18f, 0.16f, 0.12f, variantB ? 0.16f + 0.16f * (1f - night) : 0.32f);
        }
    }

    private static void InitSortingLayers(Light2D light)
    {
        // Player builds do not default this in Awake; without it the light is lit-layer-null.
        var field = typeof(Light2D).GetField("m_ApplyToSortingLayers",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (field == null) return;
        var ids = new int[SortingLayer.layers.Length];
        for (int i = 0; i < ids.Length; i++) ids[i] = SortingLayer.layers[i].id;
        field.SetValue(light, ids);
    }

    private static float Smooth(float a, float b, float v) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));

    private static Sprite MakeFlag()
    {
        const int w = 48, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = (x < 1 || y < 1 || y > h - 2) ? 0f : 1f;
                bool stripe = y > h * 0.45f && y < h * 0.70f;
                var c = stripe ? new Color(0.95f, 0.86f, 0.68f, a) : new Color(1f, 1f, 1f, a);
                px[y * w + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply();
        tex.name = "P1Flag";
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.name = "P1Flag";
        s.hideFlags = HideFlags.DontSave;
        return s;
    }

    private static Sprite MakeBeam(string name)
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                float v = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                float ax = Mathf.Exp(-Mathf.Pow(u / 0.42f, 4f));
                float ay = Mathf.Clamp01(1f - Mathf.Pow(v, 8f));
                px[y * size + x] = new Color(1f, 1f, 1f, ax * ay);
            }
        tex.SetPixels32(px);
        tex.Apply();
        tex.name = name;
        var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.name = name;
        s.hideFlags = HideFlags.DontSave;
        return s;
    }

    private static Sprite MakeRadial(string name, Color color)
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - size * 0.5f) / (size * 0.5f);
                float dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * size + x] = new Color(color.r, color.g, color.b, a * a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        tex.name = name;
        var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.name = name;
        s.hideFlags = HideFlags.DontSave;
        return s;
    }
}
