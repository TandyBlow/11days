// R55TreeOcclusionDirector.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>只在指针落在被树冠遮挡的建筑上时，平滑淡出局部树；移开恢复。</summary>
public class R55TreeOcclusionDirector : MonoBehaviour
{
    public static bool Suspended;
    private const float HoldSeconds = 0.18f;
    private readonly Dictionary<R54TreeVisual, float> timers = new Dictionary<R54TreeVisual, float>();
    private readonly HashSet<R54TreeVisual> activeThisFrame = new HashSet<R54TreeVisual>();


    public static void EnsureExists()
    {
        if (FindObjectOfType<R55TreeOcclusionDirector>() != null) return;
        var go = new GameObject("[R55TreeOcclusionDirector]");
        DontDestroyOnLoad(go);
        go.AddComponent<R55TreeOcclusionDirector>();
    }

    private void LateUpdate()
    {
        BuildManager bm = BuildManager.Instance;
        if (Suspended || bm == null || GameManager.Instance == null || GroundPicker.IsPointerOverUi() || bm.IsCarrying)
        {
            ReleaseAll();
            return;
        }
        GameState state = GameManager.Instance.CurrentState;
        if (state != GameState.Normal && state != GameState.Building) { ReleaseAll(); return; }

        Vector2 screen = Input.mousePosition;
        BuildingInstance top, solid;
        bm.PickPointerTargets(screen, out top, out solid);
        if (top != null && solid != null && top != solid)
        {
            GridSystem grid = bm.GetGrid();
            if (grid != null)
            {
                int solidOrder = solid.GetComponent<SpriteRenderer>() != null ? solid.GetComponent<SpriteRenderer>().sortingOrder : int.MinValue;
                Bounds sb = solid.GetComponent<SpriteRenderer>().bounds;
                foreach (PlacedObject placed in grid.GetAllPlacedObjects())
                {
                    BuildingInstance inst = placed != null ? placed.GetInstance() : null;
                    if (inst == null) continue;
                    R54TreeVisual treeVis = inst.GetComponent<R54TreeVisual>();
                    if (treeVis == null) continue;
                    SpriteRenderer tsr = inst.GetComponent<SpriteRenderer>();
                    if (tsr == null || tsr.sprite == null || tsr.sortingOrder <= solidOrder) continue;
                    if (!BoundsOverlap(tsr.bounds, sb)) continue;
                    if (!BuildManager.SpriteAlphaHit(tsr, PointerGround(screen))) continue;
                    activeThisFrame.Add(treeVis);
                    timers[treeVis] = HoldSeconds;
                }
            }
        }

        var keys = new List<R54TreeVisual>(timers.Keys);
        foreach (R54TreeVisual t in keys)
        {
            if (t == null) { timers.Remove(t); continue; }
            if (activeThisFrame.Contains(t))
            {
                t.SetOcclusionFaded(true);
            }
            else
            {
                float left = timers[t] - Time.unscaledDeltaTime;
                if (left <= 0f) { timers.Remove(t); t.SetOcclusionFaded(false); }
                else timers[t] = left;
            }
        }
        activeThisFrame.Clear();
    }

    private void ReleaseAll()
    {
        foreach (var kv in timers)
            if (kv.Key != null) kv.Key.SetOcclusionFaded(false);
        timers.Clear();
        activeThisFrame.Clear();
    }

    private static Vector3 PointerGround(Vector2 screen)
    {
        Vector3 g = Vector3.zero;
        Camera cam = Camera.main;
        if (cam != null) GroundPicker.TryScreenToGround(cam, screen, out g);
        return g;
    }

    private static bool BoundsOverlap(Bounds a, Bounds b)
    {
        return a.min.x < b.max.x && a.max.x > b.min.x && a.min.y < b.max.y && a.max.y > b.min.y;
    }
}
