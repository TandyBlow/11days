// IslandAmbience.cs
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>岛屿环境层：漂动的光尘、缓慢的云影，让静态背景活起来。</summary>
public class IslandAmbience : MonoBehaviour
{
    private struct Mote
    {
        public Transform tr;
        public SpriteRenderer sr;
        public Vector3 origin;
        public float speed;
        public float sway;
        public float phase;
        public float life;
        public float age;
    }

    private readonly List<Mote> motes = new List<Mote>();
    private readonly List<Transform> shadows = new List<Transform>();
    private Sprite dot;
    private Camera cam;

    [Header("日期氛围")]
    [SerializeField] private Color moteEarly = new Color(1f, 0.96f, 0.82f);
    [SerializeField] private Color moteLate = new Color(1f, 0.78f, 0.62f);
    [SerializeField] private float windEarly = 0.9f;
    [SerializeField] private float windLate = 1.15f;
    private float dayMood;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[IslandAmbience]");
            go.AddComponent<IslandAmbience>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[IslandAmbience]");
            go.AddComponent<IslandAmbience>();
        }
    }

    private void OnEnable()
    {
        GameManager.OnDayStart += HandleDayStart;
    }

    private void OnDisable()
    {
        GameManager.OnDayStart -= HandleDayStart;
    }

    private void Start()
    {
        cam = Camera.main;
        dot = MenuSpriteFactory.CreateSoftDot(32);
        BuildMotes(26);
        BuildCloudShadows(0); // 大块软阴影会盖在建筑/树冠上，关闭
        WindSway.GlobalStrength = windEarly;
    }

    private void HandleDayStart(int day)
    {
        dayMood = Mathf.Clamp01((day - 1) / 8f);
        WindSway.GlobalStrength = Mathf.Lerp(windEarly, windLate, dayMood);
    }

    private void BuildMotes(int count)
    {
        for (int i = 0; i < count; i++) SpawnMote(Random.Range(0f, 10f));
    }

    private void SpawnMote(float startAge)
    {
        var go = new GameObject("Mote");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = dot;
        sr.sortingLayerID = SortingLayer.NameToID("Building");
        sr.sortingOrder = 28000;
        var mote = new Mote
        {
            tr = go.transform,
            sr = sr,
            origin = new Vector3(Random.Range(-3.5f, 7.5f), Random.Range(-4.5f, 4.5f), 0f),
            speed = Random.Range(0.08f, 0.22f),
            sway = Random.Range(0.15f, 0.45f),
            phase = Random.Range(0f, Mathf.PI * 2f),
            life = Random.Range(7f, 14f),
            age = startAge,
        };
        go.transform.position = mote.origin;
        go.transform.localScale = Vector3.one * Random.Range(0.04f, 0.11f);
        sr.color = new Color(1f, 0.96f, 0.82f, 0f);
        motes.Add(mote);
    }

    private void BuildCloudShadows(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("CloudShadow");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = dot;
            sr.color = new Color(0.16f, 0.22f, 0.16f, 0.10f);
            sr.sortingLayerID = SortingLayer.NameToID("Building");
            sr.sortingOrder = 1;
            go.transform.position = new Vector3(Random.Range(-8f, 4f), Random.Range(-4f, 4f), 0f);
            go.transform.localScale = new Vector3(Random.Range(14f, 20f), Random.Range(6f, 9f), 1f);
            shadows.Add(go.transform);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < motes.Count; i++)
        {
            Mote m = motes[i];
            m.age += dt;
            if (m.age > m.life)
            {
                m.age = 0f;
                m.origin = new Vector3(Random.Range(-3.5f, 7.5f), Random.Range(-4.5f, 4.5f), 0f);
            }
            float t = m.age / m.life;
            float x = m.origin.x + Mathf.Sin(m.age * 0.7f + m.phase) * m.sway;
            float y = m.origin.y + m.age * m.speed;
            m.tr.position = new Vector3(x, y, 0f);
            Color tint = Color.Lerp(moteEarly, moteLate, dayMood);
            float alpha = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.5f * (1f - 0.2f * dayMood);
            m.sr.color = new Color(tint.r, tint.g, tint.b, alpha);
            motes[i] = m;
        }

        for (int i = 0; i < shadows.Count; i++)
        {
            Transform s = shadows[i];
            Vector3 p = s.position;
            p.x += 0.055f * dt;
            if (p.x > 14f) p.x = -14f;
            p.y += Mathf.Sin(Time.time * 0.05f + i) * 0.0008f;
            s.position = p;
        }
    }
}
