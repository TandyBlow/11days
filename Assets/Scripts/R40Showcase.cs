// R40 experiment: spawn four camera-projected 3D buildings in SampleScene and frame them.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R40Showcase : MonoBehaviour
{
    private static readonly string[] Names = { "hut", "shop", "bungalow", "tower" };
    private static readonly List<Material> lightMats = new List<Material>();
    public static float LightMix = 0.35f;

    public static void SetLightMix(float value)
    {
        LightMix = Mathf.Clamp01(value);
        foreach (Material m in lightMats)
            if (m != null && m.HasProperty("_LightMix")) m.SetFloat("_LightMix", LightMix);
    }
    private static readonly Vector2Int[] Cells =
    {
        new Vector2Int(8, 44), new Vector2Int(13, 44), new Vector2Int(18, 44), new Vector2Int(23, 44)
    };

    private const float GroundOffsetY = 0.2828427f;
    private float progress = 0.33f;
    private DayCycleVisual cycle;
    private MethodInfo applyGrade;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (SceneManager.GetActiveScene().name != "SampleScene") return;
        bool on = Array.IndexOf(Environment.GetCommandLineArgs(), "-r40showcase") >= 0;
#if UNITY_EDITOR
        on |= System.IO.File.Exists("_simshots/r40_showcase_on.flag");
#endif
        if (!on) return;
        var go = new GameObject("[R40Showcase]");
        DontDestroyOnLoad(go);
        go.AddComponent<R40Showcase>();
    }

    private IEnumerator Start()
    {
        progress = ReadProgress();
        while (BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null) yield return null;
        yield return new WaitForSeconds(1.6f);

        GridSystem grid = BuildManager.Instance.GetGrid();
        var roots = new List<Transform>();
        for (int i = 0; i < Names.Length; i++)
        {
            Transform t = Spawn(grid, Names[i], Cells[i]);
            if (t != null) roots.Add(t);
        }
        SpawnWalkers(grid);
        R41GroundContact.Invalidate();
        yield return new WaitForSeconds(0.5f);
        FrameCamera(roots);
        if (UIManager.Instance != null) UIManager.Instance.ShowInGameUI();
        HideHudExceptGrade();
        foreach (DawnFocusCard card in Resources.FindObjectsOfTypeAll<DawnFocusCard>())
        {
            if (card != null && card.gameObject.scene.IsValid()) card.gameObject.SetActive(false);
        }

        cycle = FindObjectOfType<DayCycleVisual>();
        if (cycle != null)
        {
            applyGrade = typeof(DayCycleVisual).GetMethod("Apply", BindingFlags.Instance | BindingFlags.NonPublic);
            // keep the grade on our requested time instead of the running clock
            cycle.enabled = false;
        }
        int hudTick = 0;
        while (true)
        {
            DayLighting.ProgressOverride = progress;
            if (applyGrade != null) applyGrade.Invoke(cycle, new object[] { progress });
            if (++hudTick % 30 == 0)
            {
                HideHudExceptGrade();
                foreach (DawnFocusCard card in Resources.FindObjectsOfTypeAll<DawnFocusCard>())
                {
                    if (card != null && card.gameObject.scene.IsValid()) card.gameObject.SetActive(false);
                }
            }
            yield return null;
        }
    }

    private float ReadProgress()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-r40time" && float.TryParse(args[i + 1], out float v)) return Mathf.Clamp01(v);
        }
#if UNITY_EDITOR
        if (System.IO.File.Exists("_simshots/r40_time.txt") &&
            float.TryParse(System.IO.File.ReadAllText("_simshots/r40_time.txt").Trim(), out float f)) return Mathf.Clamp01(f);
#endif
        return 0.33f;
    }

    private Transform Spawn(GridSystem grid, string name, Vector2Int cell)
    {
        var prefab = Resources.Load<GameObject>("R40Npr/merged/" + name + "_merged");
        if (prefab == null) prefab = Resources.Load<GameObject>("R40Npr/" + name);
        if (prefab == null)
        {
            Debug.LogError("[R40] missing prefab " + name);
            return null;
        }
        var go = Instantiate(prefab);
        go.name = "R40_" + name;
        Vector3 p = grid.GetWorldPosition(cell.x, cell.y);
        go.transform.position = new Vector3(p.x, p.y + GroundOffsetY, 0f);
        go.transform.rotation = Quaternion.identity;

        Texture2D paint = Resources.Load<Texture2D>("R40Npr/" + name + "_paint");
        Shader paintShader = Resources.Load<Shader>("Shaders/R41NprBuilding");
        if (paintShader == null) paintShader = Shader.Find("R41/NprBuilding");
        var bmat = new Material(paintShader);
        bmat.mainTexture = paint;
        Texture2D normal = Resources.Load<Texture2D>("R41Ground/" + name + "_normal");
        Texture2D ao = Resources.Load<Texture2D>("R41Ground/" + name + "_ao");
        if (normal != null) bmat.SetTexture("_NormalTex", normal);
        if (ao != null) bmat.SetTexture("_AOTex", ao);
        bmat.SetFloat("_LightMix", LightMix);
        if (name == "shop")
        {
            bmat.SetFloat("_Saturation", 0.74f); bmat.SetFloat("_Exposure", 0.90f);
            bmat.SetColor("_Tint2", new Color(0.98f, 0.98f, 0.96f));
        }
        else if (name == "bungalow")
        {
            bmat.SetFloat("_Saturation", 0.82f); bmat.SetFloat("_Exposure", 0.88f);
            bmat.SetColor("_Tint2", new Color(1.02f, 0.98f, 0.93f));
        }
        else if (name == "hut")
        {
            bmat.SetFloat("_Saturation", 0.90f); bmat.SetFloat("_Exposure", 0.94f);
            bmat.SetColor("_Tint2", new Color(1.00f, 0.99f, 0.95f));
        }
        else
        {
            bmat.SetFloat("_Saturation", 0.90f); bmat.SetFloat("_Exposure", 0.96f);
            bmat.SetColor("_Tint2", new Color(0.99f, 0.98f, 0.96f));
        }
        lightMats.Add(bmat);
        Shader glassShader = Resources.Load<Shader>("Shaders/R40NprGlass");
        if (glassShader == null) glassShader = Shader.Find("R40/NprGlass");
        Shader flagShader = Resources.Load<Shader>("Shaders/R40NprFlag");
        if (flagShader == null) flagShader = Shader.Find("R40/NprFlag");
        var gmat = new Material(glassShader);
        gmat.mainTexture = paint;
        gmat.SetFloat("_Glow", 0f);
        var fmat = new Material(flagShader);

        foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            string mn = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "";
            if (mn.Contains("glass"))
            {
                r.sharedMaterial = gmat;
            }
            else if (mn.Contains("flag"))
            {
                r.sharedMaterial = fmat;
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                if (mesh != null)
                {
                    fmat.SetFloat("_PoleX", mesh.bounds.min.x);
                    fmat.SetFloat("_FlagWidth", Mathf.Max(0.01f, mesh.bounds.size.x));
                }
            }
            else
            {
                r.sharedMaterial = bmat;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingLayerName = "Building";
        }

        var renderers = go.GetComponentsInChildren<Renderer>(true);
        float minY = float.MaxValue;
        foreach (Renderer r in renderers) minY = Mathf.Min(minY, r.bounds.min.y);
        int order = Mathf.RoundToInt(-minY * 100f);
        foreach (Renderer r in renderers) r.sortingOrder = order;
        // R41 cast shadow replaces the legacy soft dot; the old blob reads as a black dot

        Transform anchor = go.transform.Find("Anchor_Smoke");
        if (anchor != null)
        {
            R40ChimneySmoke smoke = go.AddComponent<R40ChimneySmoke>();
            smoke.Init(anchor, order);
        }
        var glowMats = new List<Material> { gmat };
        var glow = go.AddComponent<R40WindowGlow>();
        glow.Init(glowMats);
        return go.transform;
    }

    private static void HideHudExceptGrade()
    {
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name != "mama" || !t.gameObject.scene.IsValid()) continue;
            foreach (Transform child in t)
            {
                if (child.name != "DayGrade") child.gameObject.SetActive(false);
            }
            return;
        }
    }

    private static Sprite shadowSprite;

    private void AddGroundShadow(Vector3 rootPosition, int order)
    {
        if (shadowSprite == null) shadowSprite = MenuSpriteFactory.CreateSoftDot(64);
        var go = new GameObject("R40GroundShadow");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shadowSprite;
        sr.color = new Color(0.10f, 0.09f, 0.06f, 0.16f);
        sr.sortingLayerName = "Building";
        sr.sortingOrder = order - 1;
        go.transform.position = new Vector3(rootPosition.x, rootPosition.y - 0.13f, 0.02f);
        go.transform.localScale = new Vector3(1.55f, 0.62f, 1f);
    }

    private void SpawnWalkers(GridSystem grid)
    {
        Sprite sprite = Resources.Load<Sprite>("Town/villager");
        if (sprite == null) return;
        Vector3 fa = grid.GetWorldPosition(6, 42);
        Vector3 fb = grid.GetWorldPosition(28, 42);
        for (int i = 0; i < 3; i++)
        {
            var go = new GameObject("R40WalkerFront" + i);
            go.AddComponent<R40Walker>().Init(sprite, fa, fb, i / 3f, 0.20f + i * 0.02f);
        }
        Vector3 ba = grid.GetWorldPosition(12, 47);
        Vector3 bb = grid.GetWorldPosition(27, 47);
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("R40WalkerBack" + i);
            go.AddComponent<R40Walker>().Init(sprite, ba, bb, 0.25f + i * 0.4f, 0.16f);
        }
    }

    private void FrameCamera(List<Transform> roots)
    {
        Camera cam = Camera.main;
        if (cam == null || roots.Count == 0) return;
        var b = new Bounds(roots[0].position, Vector3.zero);
        foreach (Transform t in roots)
        {
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                b.Encapsulate(r.bounds);
            }
        }
        float aspect = Mathf.Max(0.1f, cam.aspect);
        float size = Mathf.Max(1.15f, Mathf.Max(b.extents.y + 0.45f, (b.extents.x + 0.30f) / aspect));
        cam.orthographicSize = size;
        cam.transform.position = new Vector3(b.center.x, b.center.y + 0.10f, -10f);
        cam.transform.rotation = Quaternion.identity;
    }
}
