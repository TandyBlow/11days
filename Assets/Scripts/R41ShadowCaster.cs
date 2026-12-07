// R41: one blurred sprite-silhouette shadow that follows the continuous sun.
using UnityEngine;

public class R41ShadowCaster : MonoBehaviour
{
    private SpriteRenderer shadow;
    private Material mat;
    private Renderer source;
    private float height;
    private float softness;
    private float strength;
    private float targetHeight;
    private Vector3 basePoint;

    public void Init(Renderer sourceRenderer, Sprite sprite, Bounds bounds, int sortingOrder, float soft, float shadowStrength)
    {
        Material baseMat = R41ShadowDirector.ShadowMaterial;
        if (baseMat == null)
        {
            Shader shader = Resources.Load<Shader>("Shaders/R41SoftShadow");
            if (shader != null) baseMat = new Material(shader) { name = "R41SoftShadow (Runtime)" };
        }
        if (baseMat == null || sprite == null)
        {
            enabled = false;
            return;
        }

        source = sourceRenderer;
        height = Mathf.Max(0.08f, bounds.size.y);
        softness = soft;
        strength = shadowStrength;
        basePoint = new Vector3(bounds.center.x, bounds.min.y, 0f);

        var go = new GameObject("R41Shadow");
        go.transform.SetParent(transform, false);
        shadow = go.AddComponent<SpriteRenderer>();
        shadow.sprite = sprite;
        mat = new Material(baseMat) { name = "R41Shadow (Instance)" };
        shadow.sharedMaterial = mat;
        shadow.sortingLayerName = "Building";
        shadow.sortingOrder = sortingOrder - 1;
        shadow.color = Color.white;

        // match the silhouette to the building's world width, then squash it onto the ground
        Vector3 parentScale = transform.lossyScale;
        float targetH = Mathf.Clamp(bounds.size.x * 0.50f, 0.06f, height * 0.60f);
        targetHeight = targetH;
        float sx = bounds.size.x / Mathf.Max(0.001f, sprite.bounds.size.x * Mathf.Abs(parentScale.x));
        float sy = targetH / Mathf.Max(0.001f, sprite.bounds.size.y * Mathf.Abs(parentScale.y));
        go.transform.localScale = new Vector3(sx, -sy, 1f);
        mat.SetFloat("_Strength", strength);
        mat.SetFloat("_BlurTexels", 7f * softness);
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
        float elev = Mathf.Clamp(DayLighting.SunElevation, 0.12f, 1f);
        float len = height * Mathf.Lerp(0.95f, 0.16f, elev) * softness;
        Vector3 offset = new Vector3(-sun.x, -sun.y * 0.55f, 0f) * len;
        // flipped silhouette: the roof shape lands on the open ground in front, the base stays at the wall
        shadow.transform.position = new Vector3(basePoint.x + offset.x, basePoint.y + offset.y + 0.02f, 0.01f);
        shadow.transform.rotation = Quaternion.Euler(0f, 0f, -sun.x * 16f);

        mat.SetFloat("_Strength", strength * DayLighting.SunStrength);
        if (shadow.sortingOrder != source.sortingOrder - 1) shadow.sortingOrder = source.sortingOrder - 1;
        float warm = 1f - Mathf.Clamp01(elev);
        mat.SetColor("_Color", Color.Lerp(new Color(0.30f, 0.28f, 0.36f), new Color(0.38f, 0.25f, 0.27f), warm));
    }

    private void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }
}
