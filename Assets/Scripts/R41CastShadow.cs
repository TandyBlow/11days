// R41: baked 3D cast shadow, rotated and faded by the live sun.
using System;
using UnityEngine;

public class R41CastShadow : MonoBehaviour
{
    [Serializable]
    private class Meta
    {
        public float[] paint;
        public float[] shadow;
        public float[] pivot;
        public float[] pivotPx;
        public int[] size;
    }

    private const float BakedAngle = 48.4f; // screen-space sun azimuth of the bake
    private SpriteRenderer shadow;
    private Material mat;
    private Renderer source;
    private float strength;
    private float baseRotation;
    private float baseScale;

    public static bool Exists(Renderer paint, string buildingName)
    {
        return Resources.Load<Texture2D>("R41Ground/" + buildingName + "_cast") != null;
    }

    public void Init(Renderer paintSource, Bounds bounds, int sortingOrder, string buildingName)
    {
        source = paintSource;
        Texture2D tex = Resources.Load<Texture2D>("R41Ground/" + buildingName + "_cast");
        TextAsset json = Resources.Load<TextAsset>("R41Ground/" + buildingName + "_cast");
        Shader shader = Resources.Load<Shader>("Shaders/R41SoftShadow");
        if (tex == null || json == null || shader == null || bounds.size.x < 0.01f)
        {
            enabled = false;
            return;
        }
        Meta meta = JsonUtility.FromJson<Meta>(json.text);
        float paintW = meta.paint[2] - meta.paint[0];
        float worldPerPx = bounds.size.x / Mathf.Max(1f, paintW);

        float pivotU = meta.pivotPx[0] / meta.size[0];
        float pivotV = 1f - meta.pivotPx[1] / meta.size[1];
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
            new Vector2(pivotU, pivotV), 100f, 0, SpriteMeshType.FullRect);

        var go = new GameObject("R41CastShadow");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(bounds.center.x, bounds.min.y, 0.004f);
        baseScale = worldPerPx * 100f;
        go.transform.localScale = Vector3.one * baseScale;
        shadow = go.AddComponent<SpriteRenderer>();
        shadow.sprite = sprite;
        mat = new Material(shader) { name = "R41CastShadow (Instance)" };
        shadow.sharedMaterial = mat;
        shadow.sortingLayerName = "Building";
        shadow.sortingOrder = sortingOrder - 1;
        shadow.color = Color.white;
        strength = 0.24f;
        baseRotation = -BakedAngle;
        mat.SetFloat("_Strength", strength);
        mat.SetFloat("_BlurTexels", 2f);
        mat.SetFloat("_AlphaCut", 0.04f);
        mat.SetColor("_Color", new Color(0.34f, 0.33f, 0.40f));
    }

    private void LateUpdate()
    {
        if (shadow == null || mat == null) return;
        if (source == null)
        {
            Destroy(shadow.gameObject);
            enabled = false;
            return;
        }
        Vector2 sun = DayLighting.LightDir;
        float angle = Mathf.Atan2(sun.y, sun.x) * Mathf.Rad2Deg;
        shadow.transform.rotation = Quaternion.Euler(0f, 0f, angle + baseRotation);
        float elev = Mathf.Clamp01(DayLighting.SunElevation);
        shadow.transform.localScale = new Vector3(
            baseScale * Mathf.Lerp(1.12f, 0.45f, elev),
            baseScale * Mathf.Lerp(1.04f, 0.88f, elev), 1f);
        mat.SetFloat("_Strength", strength * DayLighting.SunStrength * Mathf.Lerp(1.1f, 0.75f, elev));
        if (shadow.sortingOrder != source.sortingOrder - 1) shadow.sortingOrder = source.sortingOrder - 1;
    }

    private void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }
}
