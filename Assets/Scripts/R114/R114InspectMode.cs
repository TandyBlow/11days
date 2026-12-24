// R114InspectMode.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>PC 独立建筑检查入口：-r114inspect 浏览全部正式目录，切分类/朝向/变体/网格/缩放。</summary>
public class R114InspectMode : MonoBehaviour
{
    private class GalleryEntry
    {
        public R114Catalog.Item item;
        public BuildingData data;
        public R114VisualFit.Entry cfg;
        public GameObject go;
        public SpriteRenderer sr;
        public R56Storefront store;
        public R55Orientable orient;
        public int state;
        public int gx, gy, fw, fh;
        public int logicalW, logicalH;
    }

    private static readonly string[] CatKeys = { "All", "residence", "commerce", "production", "public", "road", "scenery", "NG+" };
    private static readonly string[] CatLabels = { "All", "Residence", "Commerce", "Production", "Public", "Road", "Scenery", "NG+" };
    private static readonly Vector3 CellX = new Vector3(0.1414213562f, 0.0707106781f, 0f);
    private static readonly Vector3 CellY = new Vector3(-0.1414213562f, 0.0707106781f, 0f);

    private Camera cam;
    private Transform galleryRoot, gridRoot, selRoot;
    private readonly List<GalleryEntry> entries = new List<GalleryEntry>();
    private int catIndex = 1;
    private GalleryEntry selected;
    private bool gridOn = true;
    private bool built;
    private int frame;
    private float orthoGoal = 3f;
    private Vector3 posGoal;
    private Vector2 dragStart;
    private Vector3 lastMouse;
    private bool dragging;
    private float downTime;
    private string toast = "";
    private float toastUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-r114inspect") < 0) return;
        if (FindObjectOfType<R114InspectMode>() != null) return;
        var root = new GameObject("[R114Inspector]");
        DontDestroyOnLoad(root);
        root.AddComponent<R114InspectMode>().Init();
    }

    private void Init()
    {
        Time.timeScale = 0f;
        SceneManager.sceneLoaded += OnSceneLoaded;
        CleanupScene();
        var cgo = new GameObject("R114InspectCamera");
        cgo.transform.SetParent(transform, false);
        cam = cgo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 3f;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 100f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.84f, 0.88f, 0.80f, 1f);
        cam.depth = 100;
        cgo.AddComponent<AudioListener>();
        posGoal = cam.transform.position;
        galleryRoot = new GameObject("R114Gallery").transform;
        galleryRoot.SetParent(transform, false);
        gridRoot = new GameObject("R114Grid").transform;
        gridRoot.SetParent(transform, false);
        selRoot = new GameObject("R114Sel").transform;
        selRoot.SetParent(transform, false);
        BuildGallery();
    }

    private void CleanupScene()
    {
        Scene sc = SceneManager.GetActiveScene();
        if (sc.IsValid())
        {
            foreach (GameObject go in sc.GetRootGameObjects())
                if (go != null && go != gameObject) go.SetActive(false);
        }
        var roots = new List<GameObject>();
        int n = SceneManager.sceneCount;
        for (int i = 0; i < n; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.IsValid() || s == sc) continue;
            roots.AddRange(s.GetRootGameObjects());
        }
        foreach (GameObject go in roots) if (go != null && go != gameObject) go.SetActive(false);
        foreach (MonoBehaviour mb in FindObjectsOfType<MonoBehaviour>(true))
            if (mb != null && mb != this && !mb.transform.IsChildOf(transform)) mb.enabled = false;
        foreach (Renderer r in FindObjectsOfType<Renderer>(true))
            if (r != null && !r.transform.IsChildOf(transform)) r.enabled = false;
        foreach (Canvas c in FindObjectsOfType<Canvas>(true))
            if (c != null && !c.transform.IsChildOf(transform)) c.gameObject.SetActive(false);
        foreach (Camera c in FindObjectsOfType<Camera>(true))
            if (c != null && c != cam) c.enabled = false;
        foreach (Light l in FindObjectsOfType<Light>(true))
            if (l != null) l.enabled = false;
        foreach (AudioListener a in FindObjectsOfType<AudioListener>(true))
            if (a != null && !a.transform.IsChildOf(transform)) a.enabled = false;
        if (cam != null) cam.enabled = true;
    }

    private void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        CleanupScene();
    }

    private static Vector3 W(int x, int y)
    {
        return new Vector3(x * CellX.x + y * CellY.x, x * CellX.y + y * CellY.y, 0f);
    }

    private static bool Matches(R114Catalog.Item it, string key)
    {
        if (it == null) return false;
        if (key == "All") return !it.isTrue;
        if (key == "NG+") return it.isTrue;
        return !it.isTrue && it.category == key;
    }

    private void BuildGallery()
    {
        ClearRoot(galleryRoot);
        ClearRoot(gridRoot);
        ClearRoot(selRoot);
        entries.Clear();
        selected = null;
        string key = CatKeys[catIndex];
        int cursorX = 0, cursorY = 0, rowH = 0;
        const int maxRowW = 34;
        foreach (R114Catalog.Item it in R114Catalog.All())
        {
            if (!Matches(it, key)) continue;
            BuildingData data = R114Catalog.DataFor(it);
            if (data == null || data.prefab == null) continue;
            R56Storefront tmpl = data.prefab.GetComponent<R56Storefront>();
            int fw = Mathf.Max(1, data.width), fh = Mathf.Max(1, data.height);
            int needW = fw + 3, needH = fh + 3;
            if (cursorX + needW > maxRowW) { cursorX = 0; cursorY += rowH; rowH = 0; }
            int gx = cursorX + 1, gy = cursorY + 1;
            cursorX += needW;
            rowH = Mathf.Max(rowH, needH);
            GameObject go = Instantiate(data.prefab, W(gx, gy), Quaternion.identity, galleryRoot);
            go.name = "R114_" + R114Catalog.DisplayId(it);
            var ge = new GalleryEntry
            {
                item = it, data = data, go = go, cfg = R114VisualFit.TryEntry(data.name),
                sr = go.GetComponent<SpriteRenderer>(), store = go.GetComponent<R56Storefront>(),
                orient = go.GetComponent<R55Orientable>(), gx = gx, gy = gy, fw = fw, fh = fh,
                logicalW = data.width, logicalH = data.height,
            };
            R114VisualFit.Ensure(go, data);
            int state = 0;
            if (ge.store != null) ge.store.SetState(state);
            if (ge.orient != null) ge.orient.SetState(state);
            R61Decoration dec = go.GetComponent<R61Decoration>();
            if (dec != null) dec.ApplyState(state);
            foreach (Behaviour b in go.GetComponentsInChildren<Behaviour>(true))
            {
                if (b == null) continue;
                if (b is R56Storefront || b is R61Decoration || b is R114VisualFit) continue;
                b.enabled = false;
            }
            Transform bub = go.transform.Find("InteractionBubble");
            if (bub != null) bub.gameObject.SetActive(false);
            ge.state = state;
            entries.Add(ge);
        }
        BuildGridLines();
        FitView();
        built = true;
    }

    private void ClearRoot(Transform t)
    {
        if (t == null) return;
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            GameObject go = t.GetChild(i).gameObject;
            go.SetActive(false);
            Destroy(go);
        }
    }

    private void BuildGridLines()
    {
        ClearRoot(gridRoot);
        ClearRoot(selRoot);
        if (!built && entries.Count == 0) return;
        Color cellCol = new Color(1f, 0.88f, 0.28f, 0.42f);
        Color footCol = new Color(0.2f, 0.95f, 0.45f, 0.9f);
        foreach (GalleryEntry e in entries)
        {
            if (e == null || e.go == null) continue;
            if (gridOn)
            {
                for (int dx = 0; dx < e.fw; dx++)
                    for (int dy = 0; dy < e.fh; dy++)
                        CellLoop(gridRoot, e.gx + dx, e.gy + dy, cellCol, 0.0045f, 70000);
                Loop(gridRoot, FootprintPts(e.gx, e.gy, e.fw, e.fh), footCol, 0.012f, 70003);
            }
        }
        if (selected != null && selected.go != null)
        {
            Color sc = new Color(0.3f, 0.95f, 1f, 0.95f);
            for (int dx = -1; dx <= selected.fw; dx++)
                for (int dy = -1; dy <= selected.fh; dy++)
                {
                    if (dx >= 0 && dx < selected.fw && dy >= 0 && dy < selected.fh) continue;
                    CellLoop(selRoot, selected.gx + dx, selected.gy + dy, sc, 0.007f, 70005);
                }
            Loop(selRoot, FootprintPts(selected.gx, selected.gy, selected.fw, selected.fh), new Color(1f, 1f, 1f, 1f), 0.018f, 70007);
        }
        if (selected != null && selected.sr != null && selected.sr.sprite != null)
            Loop(selRoot, new[] {
                new Vector3(selected.sr.bounds.min.x, selected.sr.bounds.min.y, 0f),
                new Vector3(selected.sr.bounds.max.x, selected.sr.bounds.min.y, 0f),
                new Vector3(selected.sr.bounds.max.x, selected.sr.bounds.max.y, 0f),
                new Vector3(selected.sr.bounds.min.x, selected.sr.bounds.max.y, 0f),
            }, new Color(1f, 0.4f, 0.75f, 0.7f), 0.006f, 70004);
    }

    private Vector3[] FootprintPts(int gx, int gy, int w, int h)
    {
        return new[] { W(gx, gy), W(gx + w, gy), W(gx + w, gy + h), W(gx, gy + h) };
    }

    private void CellLoop(Transform parent, int x, int y, Color c, float w, int order)
    {
        Loop(parent, new[] { W(x, y), W(x + 1, y), W(x + 1, y + 1), W(x, y + 1) }, c, w, order);
    }

    private void Loop(Transform parent, Vector3[] pts, Color c, float w, int order)
    {
        R114InspectOverlay.AddLoop(parent, pts, c, w, order);
    }

    private void FitView()
    {
        if (entries.Count == 0) return;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (GalleryEntry e in entries)
        {
            if (e == null || e.go == null) continue;
            foreach (Vector3 p in FootprintPts(e.gx - 1, e.gy - 1, e.fw + 2, e.fh + 2))
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            SpriteRenderer sr = e.go.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                maxY = Mathf.Max(maxY, sr.bounds.max.y);
                minY = Mathf.Min(minY, sr.bounds.min.y);
            }
        }
        float aspect = Screen.width > 0 && Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        float halfW = (maxX - minX) * 0.5f, halfH = (maxY - minY) * 0.5f;
        orthoGoal = Mathf.Max(halfW / aspect, halfH) * 1.12f + 0.1f;
        posGoal = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, -10f);
    }

    private void RefreshSelectedFootprint()
    {
        if (selected == null) return;
        Vector2Int fp = selected.store != null ? R56Storefront.Footprint(selected.data, selected.state)
            : new Vector2Int(selected.data.width, selected.data.height);
        selected.fw = fp.x; selected.fh = fp.y;
    }

    private void Update()
    {
        frame++;
        if (!built) return;
        if (frame < 5) CleanupScene();
        float dt = Time.unscaledDeltaTime;
        if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit(0);
        if (Input.GetKeyDown(KeyCode.G)) { gridOn = !gridOn; BuildGridLines(); }
        if (Input.GetKeyDown(KeyCode.F)) FitView();
        if (Input.GetKeyDown(KeyCode.Tab)) SelectNext();
        for (int i = 0; i < 8; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) { catIndex = i; BuildGallery(); }
        if (Input.GetKeyDown(KeyCode.R)) RotateSelected();
        if (Input.GetKeyDown(KeyCode.V)) VariantSelected();
        if (Input.GetKeyDown(KeyCode.Q)) orthoGoal = Mathf.Max(0.35f, orthoGoal * 0.85f);
        if (Input.GetKeyDown(KeyCode.E)) orthoGoal = Mathf.Min(20f, orthoGoal / 0.85f);
        Vector3 keyMove = Vector3.zero;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) keyMove.x -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) keyMove.x += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) keyMove.y -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) keyMove.y += 1f;
        if (keyMove.sqrMagnitude > 0f) posGoal += keyMove.normalized * cam.orthographicSize * dt * 1.8f;

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.001f && !PointerOverGui())
            orthoGoal = Mathf.Clamp(orthoGoal * Mathf.Pow(0.86f, scroll), 0.35f, 20f);

        Vector3 mp = Input.mousePosition;
        bool overGui = PointerOverGui();
        if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
        {
            dragging = true; lastMouse = mp;
        }
        if (dragging && (Input.GetMouseButton(1) || Input.GetMouseButton(2)))
        {
            Vector3 d = mp - lastMouse;
            lastMouse = mp;
            if (cam.orthographicSize > 0f)
                posGoal -= new Vector3(d.x, d.y, 0f) * (cam.orthographicSize * 2f / Mathf.Max(1, Screen.height));
        }
        if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2)) dragging = false;

        if (Input.GetMouseButtonDown(0) && !overGui)
        {
            downTime = Time.unscaledTime;
            dragStart = mp;
        }
        if (Input.GetMouseButtonUp(0) && !overGui && Time.unscaledTime - downTime < 0.4f
            && ((Vector2)mp - dragStart).sqrMagnitude < 100f)
        {
            PickAt(mp);
        }

        cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, orthoGoal, 1f - Mathf.Exp(-12f * dt));
        cam.transform.position = Vector3.Lerp(cam.transform.position, posGoal, 1f - Mathf.Exp(-12f * dt));
    }

    private bool PointerOverGui()
    {
        Vector3 m = Input.mousePosition;
        if (m.y > Screen.height - 78f) return true;
        if (selected != null && m.x < 430f && m.y < 196f) return true;
        return false;
    }

    private void PickAt(Vector3 screen)
    {
        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
        GalleryEntry best = null;
        float bestD = float.MaxValue;
        foreach (GalleryEntry e in entries)
        {
            if (e == null || e.sr == null || e.sr.sprite == null) continue;
            Bounds b = e.sr.bounds;
            if (world.x < b.min.x || world.x > b.max.x || world.y < b.min.y || world.y > b.max.y) continue;
            if (!BuildManager.SpriteAlphaHit(e.sr, world)) continue;
            Vector3 fc = W(e.gx, e.gy) + (CellX * (e.fw * 0.5f) + CellY * (e.fh * 0.5f));
            float d = ((Vector2)(fc - world)).sqrMagnitude;
            if (d < bestD) { bestD = d; best = e; }
        }
        selected = best;
        BuildGridLines();
    }

    private void SelectNext()
    {
        if (entries.Count == 0) return;
        int idx = selected != null ? entries.IndexOf(selected) : -1;
        selected = entries[(idx + 1) % entries.Count];
        FocusSelected();
    }

    private void FocusSelected()
    {
        if (selected == null) return;
        Vector3 c = W(selected.gx, selected.gy) + CellX * (selected.fw * 0.5f) + CellY * (selected.fh * 0.5f);
        posGoal = new Vector3(c.x, c.y + 0.25f, -10f);
        orthoGoal = Mathf.Clamp(Mathf.Max(selected.fw, selected.fh) * 0.55f + 0.9f, 1.2f, 4.5f);
        BuildGridLines();
    }

    private void RotateSelected()
    {
        if (selected == null)
        {
            foreach (GalleryEntry e in entries)
            {
                if (e.store != null || e.orient != null) { ToggleEntry(e); }
            }
            BuildGridLines();
            Toast("Toggled orientation for all orientable items");
            return;
        }
        ToggleEntry(selected);
        RefreshSelectedFootprint();
        BuildGridLines();
    }

    private void ToggleEntry(GalleryEntry e)
    {
        int orient = (e.state & 1) ^ 1;
        int variant = e.state >> 1;
        if (e.store != null)
        {
            e.store.SetState(orient + 2 * variant);
            e.state = e.store.State;
        }
        else if (e.orient != null)
        {
            e.orient.SetState(orient);
            e.state = orient;
        }
        else
        {
            Toast("该建筑不支持朝向切换");
            return;
        }
        Vector2Int fp = R56Storefront.Footprint(e.data, e.state);
        e.fw = fp.x; e.fh = fp.y;
        R114VisualFit fit = e.go != null ? e.go.GetComponent<R114VisualFit>() : null;
        if (fit != null) fit.ApplyNow();
    }

    private void VariantSelected()
    {
        if (selected == null) { Toast("先选择一栋建筑（左键）"); return; }
        if (selected.store == null || selected.store.VariantCount <= 1) { Toast("该建筑没有外观变体"); return; }
        int orient = selected.state & 1;
        int variant = ((selected.state >> 1) + 1) % selected.store.VariantCount;
        selected.store.SetState(orient + 2 * variant);
        selected.state = selected.store.State;
        R114VisualFit fit = selected.go.GetComponent<R114VisualFit>();
        if (fit != null) fit.ApplyNow();
        BuildGridLines();
    }

    private void Toast(string s)
    {
        toast = s;
        toastUntil = Time.unscaledTime + 2.2f;
    }

    private void OnGUI()
    {
        if (!built) return;
        float w = Screen.width, h = Screen.height;
        GUI.color = new Color(0.10f, 0.13f, 0.11f, 0.86f);
        GUI.DrawTexture(new Rect(0, 0, w, 52f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUIStyle sty = new GUIStyle(GUI.skin.button) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
        float x = 10f;
        for (int i = 0; i < CatKeys.Length; i++)
        {
            Color old = GUI.backgroundColor;
            GUI.backgroundColor = i == catIndex ? new Color(0.55f, 0.9f, 0.55f) : Color.white;
            if (GUI.Button(new Rect(x, 8f, 76f, 34f), CatLabels[i], sty)) { catIndex = i; BuildGallery(); }
            GUI.backgroundColor = old;
            x += 80f;
        }
        x += 8f;
        if (GUI.Button(new Rect(x, 8f, 84f, 34f), "Grid " + (gridOn ? "ON" : "OFF"), sty)) { gridOn = !gridOn; BuildGridLines(); }
        x += 88f;
        if (GUI.Button(new Rect(x, 8f, 70f, 34f), "Rotate", sty)) RotateSelected();
        x += 74f;
        if (GUI.Button(new Rect(x, 8f, 74f, 34f), "Variant", sty)) VariantSelected();
        x += 78f;
        if (GUI.Button(new Rect(x, 8f, 52f, 34f), "Fit", sty)) FitView();
        x += 56f;
        if (GUI.Button(new Rect(x, 8f, 44f, 34f), "Zoom-", sty)) orthoGoal = Mathf.Min(20f, orthoGoal * 1.18f);
        x += 48f;
        if (GUI.Button(new Rect(x, 8f, 44f, 34f), "Zoom+", sty)) orthoGoal = Mathf.Max(0.35f, orthoGoal * 0.84f);
        x += 48f;
        if (GUI.Button(new Rect(x, 8f, 66f, 34f), "Quit", sty)) Application.Quit(0);

        GUI.Label(new Rect(12f, 58f, w - 24f, 22f),
            "LMB select | RMB/MMB or WASD pan | Wheel/Q/E zoom | F fit | G grid | R rotate | V variant | Tab next | 1-8 category | Esc quit   Fit=" + (R114VisualFit.FitDisabled ? "OFF" : "ON"),
            new GUIStyle(GUI.skin.label) { fontSize = 13 });

        GUIStyle box = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.UpperLeft, wordWrap = true };
        Rect pr = new Rect(10f, h - 196f, 420f, 186f);
        if (selected != null)
        {
            R114VisualFit.Entry e = selected.cfg;
            int orient = selected.state & 1;
            int variant = selected.state >> 1;
            float s = e != null ? (orient == 1 ? e.scale1 : e.scale) : 1f;
            float dx = e != null ? (orient == 1 ? e.dx1 : e.dx) : 0f;
            float dy = e != null ? (orient == 1 ? e.dy1 : e.dy) : 0f;
            int rawW = e != null ? (orient == 1 ? e.rawW1 : e.rawW) : 0;
            int rawH = e != null ? (orient == 1 ? e.rawH1 : e.rawH) : 0;
            string name = selected.data.buildingName ?? "";
            string info =
                "ID: " + R114Catalog.DisplayId(selected.item) + "\n" +
                "Name: " + name + "\n" +
                "Category: " + selected.item.categoryLabel + "  Kind: " + selected.item.kind + "\n" +
                "Occupied: " + selected.fw + "x" + selected.fh + "  Data: " + selected.logicalW + "x" + selected.logicalH + "\n" +
                "Orientation: " + orient + "  Variant: " + variant + "  State: " + selected.state + "\n" +
                "Fit: " + (e != null ? e.status : "-") + "  raw " + rawW + "x" + rawH + "  scale " + s.ToString("0.###") + " dx " + dx.ToString("0.###") + " dy " + dy.ToString("0.###") + "\n" +
                "Note: " + (e != null ? e.note : "");
            GUI.Box(pr, info, box);
        }
        else
        {
            GUI.Box(pr, "Click a building to inspect (LMB).\n" + (toastUntil > Time.unscaledTime ? toast : "Tab next item."), box);
        }
        if (toastUntil > Time.unscaledTime && selected != null)
            GUI.Label(new Rect(12f, 82f, 600f, 24f), toast, new GUIStyle(GUI.skin.label) { fontSize = 14 });
    }
}
