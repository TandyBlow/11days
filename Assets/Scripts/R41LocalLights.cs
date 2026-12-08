// R41: pooled real point lights for windows, street lanterns and fire.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41LocalLights : MonoBehaviour
{
    private const int MaxLights = 6;
    private const float LightZ = -0.35f;

    private class Candidate
    {
        public Vector3 pos;
        public Color color;
        public float intensity;
        public float range;
        public float flicker;
        public float phase;
        public int priority;
    }

    private readonly Light[] pool = new Light[MaxLights];
    private readonly List<Candidate> candidates = new List<Candidate>();
    private readonly HashSet<int> litRoads = new HashSet<int>();
    private Material roadMaterial;
    private float scanTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!R41Route.Enabled) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[R41LocalLights]").AddComponent<R41LocalLights>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[R41LocalLights]").AddComponent<R41LocalLights>();
    }

    private void Start()
    {
        EnsurePool();
        QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, MaxLights);
        Shader shader = Resources.Load<Shader>("Shaders/R41LitSprite");
        if (shader != null)
        {
            roadMaterial = new Material(shader) { name = "R41LitSprite (Runtime)" };
            Texture2D paper = Resources.Load<Texture2D>("R41Ground/road_paper");
            if (paper != null) roadMaterial.SetTexture("_PaperTex", paper);
        }
    }

    // 场景切换会连子物体一起销毁灯光；按需补建，避免 Assign 空引用
    private void EnsurePool()
    {
        for (int i = 0; i < MaxLights; i++)
        {
            if (pool[i] != null) continue;
            var go = new GameObject("R41Light" + i);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.74f, 0.42f);
            l.range = 2f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false;
            pool[i] = l;
        }
    }

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 0.25f;
        EnsurePool();
        float night = Mathf.Clamp01((0.55f - DayLighting.SunStrength) / 0.55f);
        LitRoads();
        Gather(night);
        Assign(night);
    }

    private void LitRoads()
    {
        if (roadMaterial == null) return;
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Road) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sharedMaterial == roadMaterial) continue;
            if (!litRoads.Add(sr.GetInstanceID())) continue;
            sr.sharedMaterial = roadMaterial;
        }
    }

    private void Gather(float night)
    {
        candidates.Clear();
        if (night <= 0.02f) return;
        Camera cam = Camera.main;
        Vector3 focus = cam != null ? cam.transform.position : Vector3.zero;

        if (R41WindowLights.LightPoints != null)
        {
            foreach (Vector3 p in R41WindowLights.LightPoints)
                candidates.Add(new Candidate { pos = p, color = new Color(1f, 0.78f, 0.50f), intensity = 0.9f, range = 2.1f, flicker = 1.3f, phase = p.x * 7f, priority = 2 });
        }
        if (StreetLanterns.LightPoints != null)
        {
            foreach (Vector3 p in StreetLanterns.LightPoints)
                candidates.Add(new Candidate { pos = p, color = new Color(1f, 0.74f, 0.42f), intensity = 1.4f, range = 2.6f, flicker = 2.1f, phase = p.y * 5f, priority = 1 });
        }
        foreach (BuildingBurnFlicker b in Object.FindObjectsOfType<BuildingBurnFlicker>())
        {
            if (b == null || !b.IsBurning) continue;
            candidates.Add(new Candidate { pos = b.transform.position + Vector3.up * 0.45f, color = new Color(1f, 0.42f, 0.14f), intensity = 2.6f, range = 3.0f, flicker = 8f, phase = b.transform.position.x * 3f, priority = 0 });
        }

        // nearest to the camera first; fire outranks lamps and windows
        for (int i = 0; i < candidates.Count; i++)
        {
            Candidate c = candidates[i];
            c.priority = c.priority * 1000 + Mathf.RoundToInt((c.pos - focus).sqrMagnitude * 100f);
        }
        candidates.Sort((a, b) => a.priority.CompareTo(b.priority));
        if (candidates.Count > MaxLights) candidates.RemoveRange(MaxLights, candidates.Count - MaxLights);
    }

    private void Assign(float night)
    {
        float t = Time.unscaledTime;
        for (int i = 0; i < MaxLights; i++)
        {
            Light l = pool[i];
            if (i >= candidates.Count)
            {
                if (l.enabled) l.enabled = false;
                continue;
            }
            Candidate c = candidates[i];
            l.enabled = true;
            l.transform.position = new Vector3(c.pos.x, c.pos.y, LightZ);
            l.color = c.color;
            l.range = c.range;
            float flick = 0.82f + 0.18f * Mathf.Sin(t * c.flicker + c.phase);
            l.intensity = c.intensity * night * flick;
        }
    }
}
