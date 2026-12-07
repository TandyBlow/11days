// R40 showcase: a resident pacing a fixed street segment with isometric sorting.
using UnityEngine;

public class R40Walker : MonoBehaviour
{
    private SpriteRenderer sr;
    private Vector3 a;
    private Vector3 b;
    private float speed;
    private float wait;
    private bool forward = true;
    private float phase;

    public void Init(Sprite sprite, Vector3 from, Vector3 to, float startPhase, float moveSpeed)
    {
        a = from;
        b = to;
        phase = Mathf.Clamp01(startPhase);
        speed = moveSpeed;
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = "Building";
        float h = sprite != null ? sprite.bounds.size.y : 1f;
        transform.localScale = Vector3.one * (0.52f / Mathf.Max(0.01f, h));
        transform.position = Vector3.Lerp(a, b, phase);
        sr.flipX = !forward;
    }

    private void Update()
    {
        if (sr == null) return;
        if (wait > 0f)
        {
            wait -= Time.deltaTime;
        }
        else
        {
            Vector3 target = forward ? b : a;
            Vector3 delta = target - transform.position;
            delta.z = 0f;
            if (delta.magnitude < 0.03f)
            {
                forward = !forward;
                wait = Random.Range(0.4f, 1.2f);
            }
            else
            {
                Vector3 step = delta.normalized * (speed * Time.deltaTime);
                transform.position += step;
                sr.flipX = step.x < 0f;
            }
        }
        sr.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f);
    }
}
