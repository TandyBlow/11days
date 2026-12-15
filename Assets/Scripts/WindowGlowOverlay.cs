// WindowGlowOverlay.cs
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>把窗光画在日色层之后：蓝灰夜色上叠暖窗与少量门口暖光。</summary>
public class WindowGlowOverlay : MonoBehaviour
{
    private class Entry
    {
        public Transform target;
        public Vector3 offset;
        public bool groundPool;
        public float sizeWorld;
        public float baseAlpha;
        public bool fixedWorld;
        public Vector3 worldPos;
        public BuildingInstance shop;
        public Image image;
    }

    /// <summary>沿道路取的夜间暖光池数量（测试/诊断用）。</summary>
    public int RoadLampCount => lampSpots.Count;

    /// <summary>营业暖光 / 打烊冷暗；alpha 为时段强度。</summary>
    public static Color ShopLightColor(bool open, float alpha)
    {
        return open
            ? new Color(1f, 0.80f, 0.42f, alpha)
            : new Color(0.72f, 0.82f, 0.95f, alpha * 0.55f);
    }

    private RectTransform container;
    private Canvas canvas;
    private readonly List<Entry> entries = new List<Entry>();
    private readonly List<Vector3> lampSpots = new List<Vector3>();
    private int lastGlowCount = -1;
    private int lastLampCount = -1;
    private float refreshTimer;
    private Sprite dot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[WindowGlowOverlay]");
            go.AddComponent<WindowGlowOverlay>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[WindowGlowOverlay]");
            go.AddComponent<WindowGlowOverlay>();
        }
    }

    private void Start()
    {
        UIManager ui = UIManager.Instance;
        Transform parent = ui != null ? ui.InGameUIParent : null;
        if (parent == null) return;
        var go = new GameObject("WindowGlowOverlay", typeof(RectTransform));
        container = (RectTransform)go.transform;
        container.SetParent(parent, false);
        container.anchorMin = Vector2.zero;
        container.anchorMax = Vector2.one;
        container.offsetMin = Vector2.zero;
        container.offsetMax = Vector2.zero;
        // 0 是日色层；窗光要盖在它上面、HUD 下面
        container.SetSiblingIndex(1);
        canvas = container.GetComponentInParent<Canvas>();
        dot = MenuSpriteFactory.CreateSoftDot(64);
    }

    private void Update()
    {
        if (container == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 1.5f;
            RebuildIfNeeded();
        }

        float strength = WindowGlow.GlobalStrength;
        float scale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
        float pxPerWorld = Screen.height / (2f * Mathf.Max(0.01f, cam.orthographicSize)) / scale;
        foreach (Entry e in entries)
        {
            if (!e.fixedWorld && e.target == null) continue;
            Vector3 glowWorld = e.fixedWorld ? e.worldPos : e.target.position + e.offset;
            Vector3 sp = cam.WorldToScreenPoint(glowWorld);
            if (sp.z < 0f)
            {
                if (e.image.gameObject.activeSelf) e.image.gameObject.SetActive(false);
                continue;
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(container, sp, null, out Vector2 local);
            e.image.rectTransform.anchoredPosition = local;
            float world = e.sizeWorld;
            e.image.rectTransform.sizeDelta = new Vector2(world * 1.6f * pxPerWorld, world * pxPerWorld);
            float pulse = e.groundPool
                ? 1f
                : 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 2.1f + glowWorld.x * 3f);
            float alpha = e.baseAlpha * strength * pulse;
            bool closedShop = e.shop != null
                && e.shop.CurrentState == BuildingInstance.BuildingState.goodsRequired;
            if (closedShop)
            {
                e.image.color = e.groundPool
                    ? ShopLightColor(false, alpha)
                    : new Color(1f, 0.84f, 0.62f, alpha * 0.25f);
            }
            else if (e.groundPool && e.shop != null)
            {
                e.image.color = ShopLightColor(true, alpha);
            }
            else
            {
                e.image.color = e.groundPool
                    ? new Color(1f, 0.72f, 0.38f, alpha)
                    : new Color(1f, 0.82f, 0.50f, alpha);
            }
            bool visible = alpha > 0.01f;
            if (e.image.gameObject.activeSelf != visible) e.image.gameObject.SetActive(visible);
        }
    }

    private void RebuildIfNeeded()
    {
        var houses = new List<BuildingInstance>();
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null) continue;
            if (data.buildingType != BuildingType.Residential && data.buildingType != BuildingType.Commercial) continue;
            if (b.transform.Find("WindowGlow") == null) continue;
            houses.Add(b);
        }
        // 路灯：沿道路取间距 ≥2.4 的暖光池，最多 14 处
        lampSpots.Clear();
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid != null && !R55LabRuntime.IsEnabled)
        {
            foreach (PlacedObject placed in grid.GetAllPlacedObjects())
            {
                BuildingData d = placed.GetBuildingData();
                if (d == null || d.buildingType != BuildingType.Road) continue;
                Vector3 c = grid.GetWorldPosition(
                    placed.GetOriginX() + d.width / 2, placed.GetOriginY() + d.height / 2);
                bool near = false;
                foreach (Vector3 s in lampSpots)
                    if ((s - c).sqrMagnitude < 5.76f) { near = true; break; }
                if (near) continue;
                lampSpots.Add(c);
                if (lampSpots.Count >= 14) break;
            }
        }

        if (houses.Count == lastGlowCount && lampSpots.Count == lastLampCount && houses.Count > 0) return;
        lastGlowCount = houses.Count;
        lastLampCount = lampSpots.Count;

        foreach (Entry e in entries) if (e.image != null) Destroy(e.image.gameObject);
        entries.Clear();
        foreach (Vector3 spot in lampSpots)
        {
            AddEntry(null, Vector3.zero, true, 1.2f, 0.10f, spot);
            // 灯头小暖点，和 StreetLanterns 的灯身高度对齐
            AddEntry(null, Vector3.zero, false, 0.16f, 0.85f, spot + new Vector3(0f, 0.29f, 0f));
        }
        foreach (BuildingInstance house in houses)
        {
            var sr = house.GetComponent<SpriteRenderer>();
            float h = sr != null ? sr.bounds.size.y : 1.2f;
            float w = sr != null ? sr.bounds.size.x : 1.1f;
            BuildingData data = house.GetBuildingData();
            bool shop = data.buildingType == BuildingType.Commercial;
            // 窗光位置：优先用每栋的窗锚点，避免暖点落到屋顶；缺省退回 0.44h 估计
            if (data.windowAnchors != null && data.windowAnchors.Length > 0)
            {
                Bounds b = sr != null ? sr.bounds : new Bounds(house.transform.position, new Vector3(1f, 1f, 0f));
                foreach (Vector2 a in data.windowAnchors)
                {
                    Vector3 wp = new Vector3(b.min.x + Mathf.Clamp01(a.x) * b.size.x,
                        b.min.y + Mathf.Clamp01(a.y) * b.size.y, b.min.z);
                    AddEntry(house.transform, wp - house.transform.position, false, 0.30f, 0.80f,
                        default, shop ? house : null);
                }
            }
            else
            {
                AddEntry(house.transform, new Vector3(-0.14f * w, 0.44f * h, 0f), false, 0.30f, 0.80f,
                    default, shop ? house : null);
                AddEntry(house.transform, new Vector3(0.14f * w, 0.44f * h, 0f), false, 0.30f, 0.80f,
                    default, shop ? house : null);
            }
            // 商铺门口一片光池（营业暖/打烊冷），住宅只留很小一圈
            AddEntry(house.transform, new Vector3(0f, -0.12f, 0f), true, shop ? 0.9f : 0.55f,
                shop ? 0.20f : 0.08f, default, shop ? house : null);
        }
    }

    private void AddEntry(Transform target, Vector3 offset, bool groundPool, float sizeWorld, float baseAlpha,
        Vector3 fixedWorld = default, BuildingInstance shop = null)
    {
        var go = new GameObject(groundPool ? "ShopPool" : "Window", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(container, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        var img = go.AddComponent<Image>();
        img.sprite = dot;
        img.raycastTarget = false;
        entries.Add(new Entry
        {
            target = target,
            offset = offset,
            groundPool = groundPool,
            sizeWorld = sizeWorld,
            baseAlpha = baseAlpha,
            fixedWorld = target == null,
            worldPos = fixedWorld,
            shop = shop,
            image = img,
        });
    }
}
