// GroundCover.cs
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>闲置空地的小簇草：只长在可建格，建筑入口与道路自动让开。</summary>
public class GroundCover : MonoBehaviour
{
    private const int Seed = 20261205;
    private static Sprite[] tuftSprites;

    private readonly List<Transform> spawned = new List<Transform>();
    private float scanTimer = 1.2f;
    private int lastLayout = -1;
    private GridSystem grid;
    private BuildManager builder;
    private Vector3 halfCell;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[GroundCover]");
            go.AddComponent<GroundCover>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[GroundCover]");
            go.AddComponent<GroundCover>();
        }
    }

    private void OnEnable() { GameManager.OnGameStateChanged += HandleState; }
    private void OnDisable() { GameManager.OnGameStateChanged -= HandleState; }

    private void HandleState(GameState state)
    {
        // 焦土上不能再冒新草；泥地土台随建筑保留
        if (state == GameState.Finale) gameObject.SetActive(false);
    }

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 1.5f;

        builder = BuildManager.Instance;
        grid = builder != null ? builder.GetGrid() : null;
        if (grid == null) return;
        int layout = grid.GetAllPlacedObjects().Count;
        if (layout == lastLayout) return;
        lastLayout = layout;
        Rebuild();
    }

    private void Rebuild()
    {
        foreach (Transform t in spawned) if (t != null) Destroy(t.gameObject);
        spawned.Clear();
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Finale) return;

        var buildings = new List<BuildingInstance>();
        foreach (BuildingInstance b in FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled || b.GetBuildingData() == null) continue;
            buildings.Add(b);
        }
        if (buildings.Count == 0) return;

        halfCell = builder.transform.TransformVector(new Vector3(builder.cellSize, builder.cellSize, 0f)) * 0.5f;
        var rng = new System.Random(Seed);
        int clusters = Mathf.Clamp(buildings.Count, 5, 10);
        for (int i = 0; i < clusters; i++)
        {
            BuildingInstance host = buildings[rng.Next(buildings.Count)];
            if (TryFindSpot(rng, host.transform.position, buildings, out Vector3 center))
                SpawnCluster(rng, center, 3 + rng.Next(4), buildings);
        }
        for (int i = 0; i < 8; i++)
        {
            float x = (float)rng.NextDouble() * builder.gridWidth;
            float y = (float)rng.NextDouble() * builder.gridHeight;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            if (!grid.CanBuildArea(cx, cy, 1, 1)) continue;
            Vector3 pos = grid.GetWorldPosition(cx, cy) + halfCell;
            if (InApron(pos, buildings)) continue;
            SpawnTuft(rng, pos + RandomOffset(rng, 0.10f));
        }
    }

    private bool TryFindSpot(System.Random rng, Vector3 anchor, List<BuildingInstance> buildings, out Vector3 spot)
    {
        for (int i = 0; i < 24; i++)
        {
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float radius = 0.45f + (float)rng.NextDouble() * 1.35f;
            Vector3 p = anchor + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            grid.GetXY(p, out int x, out int y);
            if (x < 0 || y < 0 || x >= builder.gridWidth || y >= builder.gridHeight) continue;
            if (!grid.CanBuildArea(x, y, 1, 1)) continue;
            if (InApron(p, buildings)) continue;
            spot = p;
            return true;
        }
        spot = Vector3.zero;
        return false;
    }

    private void SpawnCluster(System.Random rng, Vector3 center, int count, List<BuildingInstance> buildings)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 p = center + RandomOffset(rng, 0.42f);
            grid.GetXY(p, out int x, out int y);
            if (x < 0 || y < 0 || x >= builder.gridWidth || y >= builder.gridHeight) continue;
            if (!grid.CanBuildArea(x, y, 1, 1)) continue;
            if (InApron(p, buildings)) continue;
            SpawnTuft(rng, p);
        }
    }

    private void SpawnTuft(System.Random rng, Vector3 position)
    {
        if (tuftSprites == null) BuildSprites();
        var go = new GameObject("Tuft");
        go.transform.SetParent(transform, false);
        go.transform.position = position;
        float scale = 0.14f + (float)rng.NextDouble() * 0.10f;
        float flip = rng.NextDouble() < 0.5 ? 1f : -1f;
        go.transform.localScale = new Vector3(scale * flip, scale, 1f);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() - 0.5f) * 16f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = tuftSprites[rng.Next(tuftSprites.Length)];
        sr.color = new Color(
            0.30f + (float)rng.NextDouble() * 0.08f,
            0.44f + (float)rng.NextDouble() * 0.10f,
            0.22f + (float)rng.NextDouble() * 0.08f,
            0.50f + (float)rng.NextDouble() * 0.25f);
        sr.sortingLayerID = SortingLayer.NameToID("Ground");
        sr.sortingOrder = 2;
        spawned.Add(go.transform);
    }

    private static Vector3 RandomOffset(System.Random rng, float radius)
    {
        float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
        float r = radius * Mathf.Sqrt((float)rng.NextDouble());
        return new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0f);
    }

    // 与 GroundShadow 的门前土台同尺寸（略放宽），避免草长在门槛上
    private static bool InApron(Vector3 p, List<BuildingInstance> buildings)
    {
        foreach (BuildingInstance b in buildings)
        {
            BuildingData data = b.GetBuildingData();
            if (data == null) continue;
            if (data.buildingType != BuildingType.Residential && data.buildingType != BuildingType.Commercial) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            float w = sr != null ? sr.bounds.size.x : 1.1f;
            float dx = (p.x - b.transform.position.x) / (0.44f * w);
            float dy = (p.y - (b.transform.position.y - 0.04f * w)) / (0.22f * w);
            if (dx * dx + dy * dy < 1f) return true;
        }
        return false;
    }

    private static void BuildSprites()
    {
        tuftSprites = new Sprite[5];
        for (int i = 0; i < tuftSprites.Length; i++) tuftSprites[i] = CreateTuftSprite(Seed + i * 97);
    }

    // 64px 水彩笔触：软边草叶 + 两次模糊，避免 1px 像素感
    private static Sprite CreateTuftSprite(int seed)
    {
        const int w = 64, h = 64;
        var rng = new System.Random(seed);
        var alpha = new float[w * h];
        int blades = 3 + rng.Next(3);
        for (int b = 0; b < blades; b++)
        {
            float bx = 12f + (float)rng.NextDouble() * 40f;
            float bh = 20f + (float)rng.NextDouble() * 26f;
            float lean = ((float)rng.NextDouble() - 0.5f) * 14f;
            float radius = 1.0f + (float)rng.NextDouble() * 0.8f;
            for (float t = 0f; t <= 1f; t += 0.015f)
            {
                float x = bx + lean * t * t;
                float y = 4f + bh * t;
                float rr = radius * (1f - 0.35f * t);
                int x0 = Mathf.FloorToInt(x - rr - 1f), x1 = Mathf.CeilToInt(x + rr + 1f);
                int y0 = Mathf.FloorToInt(y - rr - 1f), y1 = Mathf.CeilToInt(y + rr + 1f);
                for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                {
                    if (px < 0 || px >= w || py < 0 || py >= h) continue;
                    float dx = px + 0.5f - x, dy = py + 0.5f - y;
                    float g = Mathf.Exp(-(dx * dx + dy * dy) / (2f * rr * rr));
                    int idx = py * w + px;
                    if (g > alpha[idx]) alpha[idx] = g;
                }
            }
        }
        for (int pass = 0; pass < 2; pass++)
        {
            var blurred = new float[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0f;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int px = x + dx, py = y + dy;
                    if (px < 0 || px >= w || py < 0 || py >= h) continue;
                    sum += alpha[py * w + px];
                }
                blurred[y * w + x] = sum / 9f;
            }
            alpha = blurred;
        }
        var px32 = new Color32[w * h];
        for (int i = 0; i < px32.Length; i++)
            px32[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha[i] * 1.35f) * 255f));

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        tex.SetPixels32(px32);
        tex.Apply(false, false);
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }
}
