// WindSway.cs
using UnityEngine;

/// <summary>装饰物绕底部轻微摆动；幅度很小，只负责让画面不死。</summary>
public class WindSway : MonoBehaviour
{
    [SerializeField] private float amplitude = 1.1f;
    [SerializeField] private float speed = 0.75f;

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
        float angle = Mathf.Sin(t) * amplitude + Mathf.Sin(t * 2.3f) * amplitude * 0.3f;
        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, angle);
    }
}
