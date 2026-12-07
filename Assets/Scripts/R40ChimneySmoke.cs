// R40 showcase: soft chimney puffs anchored to a mesh building.
using System.Collections;
using UnityEngine;

public class R40ChimneySmoke : MonoBehaviour
{
    private static Sprite softDot;
    private Transform anchor;
    private int order;
    private float timer;

    public void Init(Transform smokeAnchor, int sortingOrder)
    {
        anchor = smokeAnchor;
        order = sortingOrder;
        timer = Random.Range(0.4f, 1.8f);
    }

    private void Update()
    {
        if (anchor == null) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = Random.Range(2.0f, 3.4f);
        StartCoroutine(Puff());
    }

    private IEnumerator Puff()
    {
        if (softDot == null) softDot = MenuSpriteFactory.CreateSoftDot(32);
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("R40SmokePuff");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = softDot;
            sr.sortingLayerName = "Building";
            sr.sortingOrder = order + 1;
            Vector3 start = anchor.position;
            go.transform.position = start;
            float t = 0f;
            float life = 2.6f + i * 0.2f;
            while (t < life)
            {
                t += Time.deltaTime;
                float k = t / life;
                go.transform.position = start + Vector3.up * (0.42f * k) + Vector3.right * (Mathf.Sin(k * 3f + i) * 0.03f);
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.18f, 0.46f, k);
                sr.color = new Color(0.93f, 0.92f, 0.88f, 0.62f * Mathf.Sqrt(1f - k));
                yield return null;
            }
            Destroy(go);
        }
    }
}
