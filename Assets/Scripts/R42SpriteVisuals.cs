// R42: gated -r42sprites candidate route; swaps building sprites for the P2/P3 offline renders.
using System;
using System.Collections.Generic;
using UnityEngine;

public class R42SpriteVisuals : MonoBehaviour
{
    private static readonly Dictionary<string, string> Map = new Dictionary<string, string>
    {
        { "Resident_01", "p2_bungalow" },
        { "Resident_02", "p2_hut" },
        { "Commercial_04", "p2_shop" },
        { "Decoration_04", "p2_tower" },
        { "Resident_03", "p3_Resident_03" },
        { "Resident_04", "p3_Resident_04" },
        { "Resident_05", "p3_Resident_05" },
        { "Resident_06", "p3_Resident_06" },
        { "Commercial_01", "p3_Commercial_01" },
        { "Commercial_02", "p3_Commercial_02" },
        { "Commercial_03", "p3_Commercial_03" },
        { "Commercial_05", "p3_Commercial_05" },
        { "Commercial_06", "p3_Commercial_06" },
        { "FarmLand_01", "p3_FarmLand_01" },
        { "Decoration_01", "p3_Decoration_01" },
    };

    private static bool Enabled()
    {
        foreach (string arg in Environment.GetCommandLineArgs())
            if (string.Equals(arg, "-r42sprites", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!Enabled()) return;
        var go = new GameObject("[R42SpriteVisuals]");
        DontDestroyOnLoad(go);
        go.AddComponent<R42SpriteVisuals>();
    }

    private readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    private void Start()
    {
        InvokeRepeating(nameof(Apply), 0.1f, 1.0f);
    }

    private void Apply()
    {
        Transform parent = BuildManager.Instance != null ? BuildManager.Instance.buildingParent : null;
        BuildingInstance[] list = parent != null
            ? parent.GetComponentsInChildren<BuildingInstance>()
            : FindObjectsOfType<BuildingInstance>();
        int swapped = 0;
        foreach (BuildingInstance b in list)
        {
            if (b == null) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null) continue;
            if (!Map.TryGetValue(data.name, out string key)) continue;
            if (!cache.TryGetValue(key, out Sprite sprite))
            {
                sprite = Resources.Load<Sprite>("R42Sprites/" + key);
                if (sprite == null) continue;
                cache[key] = sprite;
            }
            var sr = b.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != sprite)
            {
                sr.sprite = sprite;
                swapped++;
            }
        }
        if (swapped > 0) Debug.Log("[R42Sprites] swapped " + swapped + " building sprites");
    }
}
