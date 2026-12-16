// R57GroundFollower.cs
using UnityEngine;

/// <summary>路线二：贴格地面子层跟随建筑排序，位于主体下方。</summary>
public class R57GroundFollower : MonoBehaviour
{
    public SpriteRenderer root;
    private SpriteRenderer sr;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    private void LateUpdate()
    {
        if (root == null || sr == null) return;
        int o = root.sortingOrder - 1;
        if (sr.sortingOrder != o) sr.sortingOrder = o;
        if (sr.sortingLayerID != root.sortingLayerID) sr.sortingLayerID = root.sortingLayerID;
        if (sr.color != root.color) sr.color = root.color;
    }
}
