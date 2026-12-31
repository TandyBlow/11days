// CloudShadows.cs — R12.4.1：云影改为岛屿世界空间图层，随镜头平移/缩放，独立于界面与镜头速度
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CloudShadows : MonoBehaviour
{
    private const int ShadowOrder = 4000;
    private readonly List<Material> materials = new List<Material>();
    private readonly List<SpriteRenderer> layers = new List<SpriteRenderer>();
    private readonly List<Vector2> speeds = new List<Vector2>();
    private readonly List<Vector2> offsets = new List<Vector2>();
    private Texture2D tex;

    public int LayerCount => layers.Count;
    public bool IsWorldAnchored => layers.Count > 0 && layers[0] != null && layers[0].GetComponentInParent<Canvas>() == null;
    public Vector2 LayerOffset(int i) => i >= 0 && i < offsets.Count ? offsets[i] : Vector2.zero;
    public Vector2 LayerWorldPos(int i) => i >= 0 && i < layers.Count && layers[i] != null ? layers[i].transform.position : Vector3.zero;
    public Vector3 LayerWorldSize(int i) => i >= 0 && i < layers.Count && layers[i] != null ? layers[i].bounds.size : Vector3.zero;
    public int LayerSortingOrder(int i) => i >= 0 && i < layers.Count && layers[i] != null ? layers[i].sortingOrder : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            new GameObject("[CloudShadows]").AddComponent<CloudShadows>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[CloudShadows]").AddComponent<CloudShadows>();
    }

    private void Start()
    {
        tex = Resources.Load<Texture2D>("Ground/Clouds/cloud_shadow_r22");
        if (tex == null) return;
        tex.wrapMode = TextureWrapMode.Repeat;

        Shader shader = Resources.Load<Shader>("Shaders/R1241CloudShadow");
        if (shader == null) shader = Shader.Find("R1241/CloudShadow");
        if (shader == null) return;

        SpriteRenderer island = null;
        GameObject islandGo = GameObject.Find("island_draw_1");
        if (islandGo != null) island = islandGo.GetComponent<SpriteRenderer>();
        Bounds b = island != null ? island.bounds : new Bounds(new Vector3(2.9f, 0.7f, 0f), new Vector3(28f, 24f, 0f));
        Vector3 center = new Vector3(b.center.x, b.center.y, 0f);
        // 覆盖全部可玩陆地，避免图层边缘在镜头内露出直边；纹理密度与云速随尺寸同比放大
        const float Grow = 6f;
        Vector3 size = new Vector3(b.size.x * 1.25f * Grow, b.size.y * 1.25f * Grow, 1f);

        Sprite quad = MakeQuadSprite();
        int layerId = island != null ? island.sortingLayerID : 0;
        AddLayer(quad, shader, layerId, center, size, new Color(0.10f, 0.16f, 0.14f, 0.085f), new Vector2(1.35f * Grow, 1.35f * Grow), new Vector2(0.0022f, 0.0011f));
        AddLayer(quad, shader, layerId, center, size, new Color(0.12f, 0.18f, 0.17f, 0.055f), new Vector2(2.1f * Grow, 2.1f * Grow), new Vector2(-0.0013f, 0.0007f));
    }

    private void AddLayer(Sprite quad, Shader shader, int layerId, Vector3 center, Vector3 size, Color tint, Vector2 tiling, Vector2 speed)
    {
        var go = new GameObject("CloudLayer" + layers.Count, typeof(SpriteRenderer));
        go.transform.SetParent(transform, false);
        go.transform.position = center;
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = quad;
        sr.sortingLayerID = layerId;
        sr.sortingOrder = ShadowOrder;
        sr.color = Color.white;
        // 1x1 白贴图 sprite 的 bounds 为 1 单位，直接缩放到岛屿范围
        go.transform.localScale = new Vector3(size.x, size.y, 1f);

        var mat = new Material(shader) { hideFlags = HideFlags.DontSave, name = "R1241CloudShadow" + layers.Count };
        mat.SetTexture("_MainTex", tex);
        mat.SetColor("_Color", tint);
        mat.SetVector("_Tiling", new Vector4(tiling.x, tiling.y, 0f, 0f));
        mat.SetVector("_Offset", new Vector4(0f, 0f, 0f, 0f));
        sr.sharedMaterial = mat;
        materials.Add(mat);
        layers.Add(sr);
        speeds.Add(speed);
        offsets.Add(Vector2.zero);
    }

    private static Sprite MakeQuadSprite()
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        t.SetPixel(0, 0, Color.white);
        t.Apply(false, false);
        var sp = Sprite.Create(t, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
        sp.hideFlags = HideFlags.DontSave;
        return sp;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < materials.Count; i++)
        {
            Vector2 o = offsets[i] + speeds[i] * dt;
            offsets[i] = o;
            if (materials[i] != null) materials[i].SetVector("_Offset", new Vector4(o.x, o.y, 0f, 0f));
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < materials.Count; i++)
            if (materials[i] != null) Destroy(materials[i]);
        materials.Clear();
    }
}
