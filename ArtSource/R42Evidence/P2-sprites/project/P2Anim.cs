using UnityEngine;

public class P2FlagWave : MonoBehaviour
{
    private float phase;
    private Vector3 baseScale;

    private void Start()
    {
        phase = Random.value * Mathf.PI * 2f;
        baseScale = transform.localScale;
    }

    private void Update()
    {
        float t = Time.time * 2.1f + phase;
        transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t) * 7f);
        transform.localScale = new Vector3(baseScale.x,
            baseScale.y * (1f + 0.04f * Mathf.Sin(t * 1.7f)), baseScale.z);
    }
}

public class P2Smoke : MonoBehaviour
{
    public int index;
    private Vector3 home;
    private SpriteRenderer sr;

    private void Start()
    {
        home = transform.position;
        sr = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        float t = Mathf.Repeat(Time.time * 0.22f + index * 0.33f, 1f);
        transform.position = home + Vector3.up * (t * 0.5f);
        transform.localScale = Vector3.one * (0.14f + index * 0.03f + t * 0.12f);
        if (sr == null) return;
        Color c = sr.color;
        c.a = (1f - t) * 0.22f;
        sr.color = c;
    }
}
