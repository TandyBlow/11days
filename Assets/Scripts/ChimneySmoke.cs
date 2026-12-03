// ChimneySmoke.cs
using System.Collections;
using UnityEngine;

/// 屋顶炊烟：给住宅加一点生活气息，一次只冒一缕。
public class ChimneySmoke : MonoBehaviour
{
    private static Sprite softDot;
    private float timer;

    private void Start() => timer = Random.Range(0.5f, 2.5f);

    private void Update()
    {
        if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Normal) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = Random.Range(2.2f, 3.8f);
        StartCoroutine(Puff());
    }

    private IEnumerator Puff()
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) yield break;
        if (softDot == null) softDot = MenuSpriteFactory.CreateSoftDot(32);

        var go = new GameObject("ChimneyPuff");
        var puff = go.AddComponent<SpriteRenderer>();
        puff.sprite = softDot;
        puff.sortingLayerID = sr.sortingLayerID;
        puff.sortingOrder = sr.sortingOrder + 1;
        Vector3 start = sr.bounds.center + Vector3.up * (sr.bounds.extents.y * 0.85f);
        go.transform.position = start;
        float t = 0f;
        const float life = 2.4f;
        while (t < life)
        {
            t += Time.deltaTime;
            float k = t / life;
            go.transform.position = start + Vector3.up * (0.35f * k);
            go.transform.localScale = Vector3.one * Mathf.Lerp(0.10f, 0.26f, k);
            puff.color = new Color(0.93f, 0.92f, 0.88f, 0.22f * (1f - k));
            yield return null;
        }
        Destroy(go);
    }
}
