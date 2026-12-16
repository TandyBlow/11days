// EndingTour.cs
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>结局前的镜头巡游：每个结局三镜，按实际存活建筑取景。</summary>
public static class EndingTour
{
    public struct Shot
    {
        public Vector3 center;
        public float size;
        public float hold;
    }

    public static List<Shot> BuildShots(string kind)
    {
        var shots = new List<Shot>();
        Vector3 fallback = Camera.main != null
            ? new Vector3(Camera.main.transform.position.x, Camera.main.transform.position.y, 0f)
            : Vector3.zero;
        bool bad = kind == "bad";
        bool isTrue = kind == "true";

        TryBounds(d => d.buildingType != BuildingType.Road, out Bounds town, out bool hasTown);
        TryBounds(d => d.buildingType == BuildingType.Residential, out Bounds homes, out bool hasHomes);
        TryBounds(isTrue
            ? (System.Func<BuildingData, bool>)(d => d.isSpecialReplacement || d.name == "Decoration_03"
                || (EconomyR3Mode.Enabled && d.name == "heart_of_sea"))
            : d => d.name == "Decoration_02", out Bounds landmark, out bool hasLandmark);

        if (bad)
        {
            // 废墟全景 → 城镇近景 → 空岛远景（最后一镜固定拉远，避免和全景重复）
            if (hasTown) shots.Add(Fit(town, 4.2f, 6.2f, -0.9f, 1.2f));
            if (hasTown) shots.Add(Fit(town, 2.8f, 4.2f, 0f, 1.2f));
            shots.Add(hasTown
                ? ShotAt(new Vector3(town.center.x - 0.9f, town.center.y - 0.2f, 0f), 5.4f)
                : ShotAt(fallback + new Vector3(1f, -0.6f, 0f), 4.6f));
        }
        else
        {
            // 地标 → 幸存住宅 → 城镇远景
            if (hasLandmark) shots.Add(Fit(landmark, 2.6f, 3.4f, 0f, 1.2f));
            if (hasHomes) shots.Add(Fit(homes, 2.8f, 4.2f, -0.4f, 1.2f));
            else if (hasTown) shots.Add(Fit(town, 3.2f, 4.4f, 0f, 1.2f));
            shots.Add(hasTown ? Wide(town, -0.9f, isTrue ? 4.6f : 5.2f) : ShotAt(fallback, 4.6f));
        }
        while (shots.Count < 3) shots.Add(ShotAt(fallback, 4.6f));
        return shots;
    }

    public static IEnumerator Play(string kind)
    {
        Camera cam = Camera.main;
        if (cam == null) yield break;
        var controller = cam.GetComponent<CameraController>();
        if (controller != null) controller.SetCinematic(true);
        foreach (Shot shot in BuildShots(kind))
        {
            if (controller != null)
                yield return controller.MoveToView(
                    new Vector3(shot.center.x, shot.center.y, -10f), shot.size, 1.5f);
            yield return new WaitForSeconds(shot.hold);
        }
        if (controller != null) controller.SetCinematic(false);
    }

    private static Shot Fit(Bounds b, float min, float max, float offsetX, float hold)
    {
        float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
        float size = Mathf.Clamp(Mathf.Max(b.extents.y, b.extents.x / aspect) * 1.18f, min, max);
        return new Shot { center = new Vector3(b.center.x + offsetX, b.center.y, 0f), size = size, hold = hold };
    }

    private static Shot Wide(Bounds b, float offsetX, float maxSize)
    {
        return Fit(b, 4f, maxSize, offsetX, 1.4f);
    }

    private static Shot ShotAt(Vector3 center, float size)
    {
        return new Shot { center = center, size = size, hold = 1.2f };
    }

    private static void TryBounds(System.Func<BuildingData, bool> filter, out Bounds bounds, out bool has)
    {
        bounds = default;
        has = false;
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData d = b.GetBuildingData();
            if (d == null || !filter(d)) continue;
            var r = b.GetComponent<Renderer>();
            if (r == null) continue;
            if (!has) { bounds = r.bounds; has = true; }
            else bounds.Encapsulate(r.bounds);
        }
    }
}
