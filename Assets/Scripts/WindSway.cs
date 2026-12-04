using UnityEngine;

/// <summary>装饰物绕底部轻微摆动；低频阵风让不同树不同步。</summary>
public class WindSway : MonoBehaviour
{
    [SerializeField, Range(0f, 4f)] private float amplitude = 1.5f;
    [SerializeField, Range(0.05f, 3f)] private float speed = 0.6f;
    [SerializeField, Range(0f, 1f)] private float gust = 0.45f;

    public static float GlobalStrength = 1f;

    private Quaternion baseRotation;
    private float phase;

    private void Awake()
    {
        baseRotation = transform.localRotation;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void OnEnable()
    {
        baseRotation = transform.localRotation;
    }

    private void LateUpdate()
    {
        float t = Time.time * speed + phase;
        float breeze = Mathf.PerlinNoise(Time.time * 0.07f + phase, 0.37f);
        float strength = GlobalStrength * Mathf.Lerp(1f - gust, 1f + gust, breeze);
        float angle = Mathf.Sin(t) * amplitude * strength
                    + Mathf.Sin(t * 1.7f + 0.6f) * amplitude * 0.25f * strength;
        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, angle);
    }
}
