// StreetLanterns.cs
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>沿道路摆小灯柱；灯头的光由 WindowGlowOverlay 画在日色层之后。</summary>
public class StreetLanterns : MonoBehaviour
{
    public int LampCount => lamps.Count;

    /// <summary>灯头世界坐标，供 R41 真实点光池使用。</summary>
    public static readonly List<Vector3> LightPoints = new List<Vector3>();

    private const float Spacing = 2.4f;
    private const int MaxLamps = 14;
    private static Sprite lampSprite;
    private readonly List<GameObject> lamps = new List<GameObject>();
    private float scanTimer = 1.5f;
    private int lastLayout = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (IslandStyleR52.Available) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[StreetLanterns]");
            go.AddComponent<StreetLanterns>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[StreetLanterns]");
            go.AddComponent<StreetLanterns>();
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
        Rebuild(grid);
    }

    private void Rebuild(GridSystem grid)
    {
        foreach (GameObject go in lamps) if (go != null) Destroy(go);
        lamps.Clear();
        if (lampSprite == null) lampSprite = CreateLampSprite();

        var spots = new List<Vector3>();
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingData d = placed.GetBuildingData();
            if (d == null || d.buildingType != BuildingType.Road) continue;
            Vector3 c = grid.GetWorldPosition(
                placed.GetOriginX() + d.width / 2, placed.GetOriginY() + d.height / 2);
            bool near = false;
            foreach (Vector3 s in spots)
                if ((s - c).sqrMagnitude < Spacing * Spacing) { near = true; break; }
            if (near) continue;
            spots.Add(c);
            if (spots.Count >= MaxLamps) break;
        }

        foreach (Vector3 spot in spots)
        {
            var go = new GameObject("StreetLantern");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(spot.x, spot.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = lampSprite;
            sr.sortingLayerID = SortingLayer.NameToID("Building");
            var sorter = go.AddComponent<IsometricSorter>();
            sorter.Initialize(true, 100f, 0);
            lamps.Add(go);
        }
        LightPoints.Clear();
        foreach (Vector3 spot in spots) LightPoints.Add(spot + new Vector3(0f, 0.32f, 0f));
    }

    // 32x56：深木柱 + 和纸灯身 + 深红上下盖；pivot 在柱脚
    private static Sprite CreateLampSprite()
    {
        const int w = 32, h = 56;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color32 c = new Color32(0, 0, 0, 0);
            // 柱
            if (x >= 15 && x <= 17 && y >= 0 && y <= 40)
                c = x == 15 ? new Color32(96, 72, 48, 255) : new Color32(62, 46, 32, 255);
            // 横臂
            if (y >= 37 && y <= 40 && x >= 7 && x <= 25)
                c = new Color32(58, 43, 30, 255);
            // 灯身椭圆
            float dx = (x + 0.5f - 16f) / 7.2f;
            float dy = (y + 0.5f - 29f) / 8.2f;
            float d = dx * dx + dy * dy;
            if (d <= 1f)
            {
                float edge = Mathf.Clamp01((1f - d) * 4f);
                float grad = (y - 21f) / 16f;
                byte r = (byte)Mathf.Lerp(238f, 252f, grad);
                byte g = (byte)Mathf.Lerp(186f, 224f, grad);
                byte b = (byte)Mathf.Lerp(112f, 168f, grad);
                // 竹骨
                int rib = (x + 1) % 4;
                if (x > 10 && x < 22 && rib == 0) { r -= 26; g -= 30; b -= 24; }
                c = new Color32(r, g, b, (byte)(edge * 255f));
            }
            // 上下盖
            if (y >= 36 && y <= 38 && x >= 9 && x <= 23) c = new Color32(92, 44, 32, 255);
            if (y >= 20 && y <= 22 && x >= 9 && x <= 23) c = new Color32(92, 44, 32, 255);
            px[y * w + x] = c;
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
