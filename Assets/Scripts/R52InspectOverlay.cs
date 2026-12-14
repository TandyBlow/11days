// R52InspectOverlay.cs
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TOWN_AUDIT_OVERLAY
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>R52 phase-1 inspection: switchable buildable-plan polygons + measured readouts (-r52inspect key).</summary>
public class R52InspectOverlay : MonoBehaviour
{
    [Serializable] private class PlanPoint { public float x, y; }
    [Serializable] private class Plan { public string key, title, note; public float area; public int cells; public PlanPoint[] points; }
    [Serializable] private class PlanFile { public Plan[] plans; }

    private static string argPlan;
    private static readonly string[] Order = { "old", "A", "B25", "B50", "C" };
    private PlanFile file;
    private Plan current;
    private GameObject lineRoot;
    private Material lineMat;
    private int sortingLayerId;
    private GUIStyle style;
    private int measuredInside = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-r52inspect") argPlan = args[i + 1];
        if (string.IsNullOrEmpty(argPlan) || argPlan == "none") return;
        if (argPlan == "on") argPlan = "A";
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene" && FindObjectOfType<R52InspectOverlay>() == null)
                new GameObject("[R52InspectOverlay]").AddComponent<R52InspectOverlay>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[R52InspectOverlay]").AddComponent<R52InspectOverlay>();
    }

    private IEnumerator Start()
    {
        float wait = 0f;
        while ((BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null) && wait < 8f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }
        var ta = Resources.Load<TextAsset>("R52/plans");
        if (ta == null) yield break;
        file = JsonUtility.FromJson<PlanFile>(ta.text);
        lineMat = new Material(Shader.Find("Sprites/Default"));
        sortingLayerId = SortingLayer.NameToID("Building");
        Select(argPlan);
    }

    private void Update()
    {
        if (file == null) return;
        if (Input.GetKeyDown(KeyCode.Alpha1)) Select("old");
        if (Input.GetKeyDown(KeyCode.Alpha2)) Select("A");
        if (Input.GetKeyDown(KeyCode.Alpha3)) Select("B25");
        if (Input.GetKeyDown(KeyCode.Alpha4)) Select("B50");
        if (Input.GetKeyDown(KeyCode.Alpha5)) Select("C");
    }

    private void Select(string key)
    {
        if (file == null) return;
        current = null;
        foreach (Plan p in file.plans) if (p.key == key) current = p;
        if (current == null) return;
        if (lineRoot != null) Destroy(lineRoot);
        lineRoot = new GameObject("R52PlanLines");
        int n = current.points.Length;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = new Vector3(current.points[i].x, current.points[i].y, -0.06f);
            Vector3 b = new Vector3(current.points[(i + 1) % n].x, current.points[(i + 1) % n].y, -0.06f);
            var go = new GameObject("e" + i);
            go.transform.SetParent(lineRoot.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.material = lineMat;
            lr.useWorldSpace = true;
            lr.startWidth = 0.022f;
            lr.endWidth = 0.022f;
            lr.startColor = current.key == "old" ? new Color(1f, 1f, 1f, 0.95f) : new Color(1f, 0.92f, 0.3f, 1f);
            lr.endColor = lr.startColor;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.sortingLayerID = sortingLayerId;
            lr.sortingOrder = 70010;
            lr.numCapVertices = 2;
        }
        measuredInside = MeasureInside(current);
    }

    private static bool Inside(PlanPoint[] pts, float x, float y)
    {
        int hits = 0;
        for (int i = 0; i < pts.Length; i++)
        {
            PlanPoint a = pts[i], b = pts[(i + 1) % pts.Length];
            if ((a.y > y) != (b.y > y))
            {
                float xi = (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x;
                if (x < xi) hits++;
            }
        }
        return (hits & 1) == 1;
    }

    private int MeasureInside(Plan p)
    {
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null) return -1;
        int count = 0;
        for (int x = 0; x < grid.width; x++)
        {
            for (int y = 0; y < grid.height; y++)
            {
                Vector3 c0 = grid.GetWorldPosition(x, y);
                Vector3 ex = grid.GetWorldPosition(x + 1, y) - c0;
                Vector3 ey = grid.GetWorldPosition(x, y + 1) - c0;
                Vector3 ctr = c0 + 0.5f * (ex + ey);
                if (Inside(p.points, ctr.x, ctr.y)) count++;
            }
        }
        return count;
    }

    private void OnGUI()
    {
        if (current == null) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = false };
            style.normal.textColor = Color.white;
        }
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        Camera cam = Camera.main;
        var iso = GameObject.Find("island_draw_1");
        SpriteRenderer sr = iso != null ? iso.GetComponent<SpriteRenderer>() : null;
        float ortho = cam != null ? cam.orthographicSize : 0f;
        float ppw = ortho > 0f ? Screen.height / (2f * ortho) : 0f;
        int placed = 0;
        if (grid != null)
        {
            var list = new List<PlacedObject>();
            foreach (PlacedObject po in grid.GetAllPlacedObjects()) if (po != null) list.Add(po);
            placed = list.Count;
        }
        string txt = "R52 PLAN " + current.key + "  |  " + current.note + "\n" +
                     "polygon pts " + current.points.Length + " (audit area " + current.area.ToString("0.0") + " wu2, audit cells " + current.cells + ")\n" +
                     "runtime cells with centre inside: " + measuredInside + "  |  placed objects: " + placed + "\n" +
                     "grid " + (grid != null ? grid.width + "x" + grid.height + " cellSize " + grid.cellSize : "n/a") + "\n" +
                     "camera ortho " + ortho.ToString("0.00") + " -> " + ppw.ToString("0.0") + " px/world; 4x4 diamond " + (ppw * 1.13137f).ToString("0.0") + " px\n" +
                     "screen " + Screen.width + "x" + Screen.height + "  |  island sprite " + (sr != null && sr.sprite != null ? sr.sprite.name + " " + sr.sprite.rect.width + "x" + sr.sprite.rect.height + " ppu " + sr.sprite.pixelsPerUnit : "n/a") + "\n" +
                     "keys 1=old 2=A 3=B25 4=B50 5=C";
        GUI.color = new Color(0f, 0f, 0f, 0.62f);
        GUI.DrawTexture(new Rect(10, 10, 620, 146), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(20, 16, 620, 140), txt, style);
    }
}
#endif
