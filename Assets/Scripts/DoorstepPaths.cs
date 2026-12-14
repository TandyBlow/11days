// DoorstepPaths.cs
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>门前小径：住宅/商铺前角连到最近的道路；没有近路时保持土台。</summary>
public class DoorstepPaths : MonoBehaviour
{
    private const int PathOrder = -1001;
    private static Sprite pathSprite;
    private float scanTimer = 1.5f;
    private int lastLayout = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (IslandStyleR52.Available) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[DoorstepPaths]");
            go.AddComponent<DoorstepPaths>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[DoorstepPaths]");
            go.AddComponent<DoorstepPaths>();
        }
    }

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 2f;
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null) return;
        int layout = grid.GetAllPlacedObjects().Count;
        if (layout == lastLayout) return;
        lastLayout = layout;
        Refresh(bm, grid);
    }

    private void Refresh(BuildManager bm, GridSystem grid)
    {
        var roads = new List<Vector3>();
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingData data = placed.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Road) continue;
            Vector3 center = grid.GetWorldPosition(
                placed.GetOriginX() + data.width / 2, placed.GetOriginY() + data.height / 2);
            roads.Add(center);
        }
        if (pathSprite == null) pathSprite = CreatePathSprite();

        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null) continue;
            if (data.buildingType != BuildingType.Residential && data.buildingType != BuildingType.Commercial) continue;
            UpdatePath(b, data, roads, grid);
        }
    }

    private void UpdatePath(BuildingInstance b, BuildingData data, List<Vector3> roads, GridSystem grid)
    {
        Vector3 door = b.transform.position;
        // 门朝屏幕下方；允许接近横向的路，仍不钻到屋后
        Vector2 front = new Vector2(0f, -1f);
        Vector3 best = Vector3.zero;
        float bestDistance = 1.9f;
        foreach (Vector3 road in roads)
        {
            Vector2 delta = new Vector2(road.x - door.x, road.y - door.y);
            if (delta.y > 0.1f) continue;
            float d = delta.magnitude;
            if (d < 0.2f || d >= bestDistance) continue;
            if (Vector2.Angle(delta.normalized, front) > 82f) continue;
            bestDistance = d;
            best = road;
        }

        Vector2 direction;
        float length;
        if (bestDistance < 1.9f)
        {
            Vector2 delta = new Vector2(best.x - door.x, best.y - door.y);
            direction = delta.normalized;
            length = Mathf.Clamp(delta.magnitude - 0.16f, 0.35f, 1.4f);
        }
        else
        {
            // 没有前侧道路也给一段门前小径，入口不再直接踩草
            direction = front;
            length = 0.45f;
        }

        Transform existing = b.transform.Find("DoorstepPath");
        if (existing == null)
        {
            var go = new GameObject("DoorstepPath");
            go.transform.SetParent(b.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pathSprite;
            sr.color = new Color(0.62f, 0.55f, 0.43f, 0.92f);
            sr.sortingLayerID = SortingLayer.NameToID("Building");
            sr.sortingOrder = PathOrder;
            existing = go.transform;
        }
        existing.gameObject.SetActive(true);

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        float invRootScale = 1f / Mathf.Max(0.0001f, b.transform.lossyScale.x);
        existing.localPosition = new Vector3(0f, 0.02f * invRootScale, 0f);
        existing.localRotation = Quaternion.Euler(0f, 0f, angle);
        float width = 0.24f;
        float unitW = Mathf.Max(0.001f, pathSprite.bounds.size.x);
        float unitH = Mathf.Max(0.001f, pathSprite.bounds.size.y);
        existing.localScale = new Vector3(width / unitW * invRootScale, length / unitH * invRootScale, 1f);
    }

    // 48x96 石径：长轴 y，pivot 在门端；边缘羽化
    private static Sprite CreatePathSprite()
    {
        const int w = 48, h = 96;
        var rng = new System.Random(3217);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = Mathf.Abs(x + 0.5f - w * 0.5f) / (w * 0.5f);
            float dy = Mathf.Abs(y + 0.5f - h * 0.5f) / (h * 0.5f);
            float d = dx * dx + dy * dy * 0.15f;
            float edge = 1f - Mathf.SmoothStep(0.62f, 1f, d);
            float mott = 0.72f + Mathf.PerlinNoise(x * 0.18f + 4f, y * 0.09f + 2f) * 0.28f;
            int joint = (y % 24 == 0) ? 26 : 0;
            byte tone = (byte)Mathf.Clamp(150f * mott - joint, 60f, 235f);
            px[y * w + x] = new Color32(tone, tone, tone, (byte)(Mathf.Clamp01(edge) * 255f));
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        tex.SetPixels32(px);
        tex.Apply(false, false);
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f, 0,
            SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }
}
