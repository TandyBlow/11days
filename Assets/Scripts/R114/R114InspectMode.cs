// R114InspectMode.cs
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>PC 独立建筑检查入口：-r114inspect / -r115inspect。显示逻辑占地(绿)、真实接地轮廓(青)、越界(红)、未覆盖(黄)、中心点与误差数值，可切换原画/修复后。</summary>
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
        public Sprite runtimeSprite;
    }

    [Serializable]
    private class R1171Entry { public string id, name, decision, summary, metrics, new0, old0, new1, old1; }

    [Serializable]
    private class R1171Info { public R1171Entry[] entries; }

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
    private bool annotOn = true;
    private bool origView;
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
    private static bool r1171;
    private int cmpMode;
    private R1171Info r1171Info;
    private readonly Dictionary<string, Sprite> cmpSprites = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        bool is1171 = Array.IndexOf(args, "-r1171inspect") >= 0;
        if (Array.IndexOf(args, "-r114inspect") < 0 && Array.IndexOf(args, "-r115inspect") < 0 && !is1171) return;
        if (FindObjectOfType<R114InspectMode>() != null) return;
        r1171 = is1171;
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
        if (r1171)
        {
            TextAsset ta = Resources.Load<TextAsset>("R1171/inspect");
            if (ta != null) r1171Info = JsonUtility.FromJson<R1171Info>(ta.text);
        }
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

    private static Vector3 W(float x, float y)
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
            if (r1171 && Find1171(R114Catalog.DisplayId(it)) == null) continue;
            BuildingData data = R114Catalog.DataFor(it);
            if (data == null || data.prefab == null) continue;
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
            ge.runtimeSprite = ge.sr != null ? ge.sr.sprite : null;
            entries.Add(ge);
            if (r1171 && cmpMode != 0) ApplyCmpTo(ge);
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

    private static float PolyArea(List<Vector2> p)
    {
        float s = 0f;
        for (int i = 0; i < p.Count; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % p.Count];
            s += a.x * b.y - b.x * a.y;
        }
        return Mathf.Abs(s) * 0.5f;
    }

    private static List<Vector2> ClipHalf(List<Vector2> poly, float a, float b, float c)
    {
        var outp = new List<Vector2>();
        if (poly == null || poly.Count == 0) return outp;
        Vector2 prev = poly[poly.Count - 1];
        float dPrev = a * prev.x + b * prev.y + c;
        bool inPrev = dPrev >= 0f;
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 cur = poly[i];
            float dCur = a * cur.x + b * cur.y + c;
            bool inCur = dCur >= 0f;
            if (inCur)
            {
                if (!inPrev) outp.Add(prev + (cur - prev) * (dPrev / (dPrev - dCur)));
                outp.Add(cur);
            }
            else if (inPrev)
            {
                outp.Add(prev + (cur - prev) * (dPrev / (dPrev - dCur)));
            }
            prev = cur; dPrev = dCur; inPrev = inCur;
        }
        return outp;
    }

    private static bool PointInPoly(Vector2[] poly, float x, float y)
    {
        if (poly == null || poly.Length < 3) return false;
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if ((poly[i].y > y) != (poly[j].y > y) &&
                x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        }
        return inside;
    }

    private Vector2[] GroundWorldPoints(GalleryEntry e)
    {
        float[] raw = R114VisualFit.GroundPoly(e.cfg, e.state & 1);
        if (raw == null || raw.Length < 6) raw = new[] { 0f, 0f, e.fw, 0f, e.fw, e.fh, 0f, e.fh };
        float s = 1f, du = 0f, dv = 0f;
        if (!origView) R114VisualFit.MapFit(e.cfg, e.state & 1, out s, out du, out dv);
        int n = raw.Length / 2;
        bool flip = e.sr != null && e.sr.flipX;
        var pts = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float u = raw[i * 2] * s + du;
            float v = raw[i * 2 + 1] * s + dv;
            if (flip) { float t = u; u = v; v = t; }
            pts[i] = new Vector2(e.gx + u, e.gy + v);
        }
        return pts;
    }

    private void BuildGridLines()
    {
        ClearRoot(gridRoot);
        ClearRoot(selRoot);
        if (!built && entries.Count == 0) return;
        Color cellCol = new Color(1f, 0.88f, 0.28f, 0.35f);
        Color footCol = new Color(0.2f, 0.95f, 0.45f, 0.95f);
        foreach (GalleryEntry e in entries)
        {
            if (e == null || e.go == null) continue;
            if (gridOn)
            {
                for (int dx = 0; dx < e.fw; dx++)
                    for (int dy = 0; dy < e.fh; dy++)
                        CellLoop(gridRoot, e.gx + dx, e.gy + dy, cellCol, 0.003f, 70000);
                Loop(gridRoot, FootprintPts(e.gx, e.gy, e.fw, e.fh), footCol, 0.011f, 70003);
            }
            if (annotOn && e.cfg != null && e.cfg.cls != "placeholder" && !(r1171 && cmpMode != 0))
                Loop(gridRoot, MapPts(GroundWorldPoints(e)), new Color(0.1f, 0.9f, 1f, 0.75f), 0.006f, 70004);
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
            Loop(selRoot, FootprintPts(selected.gx, selected.gy, selected.fw, selected.fh), new Color(0.2f, 1f, 0.45f, 1f), 0.016f, 70007);
            if (annotOn && selected.cfg != null && !(r1171 && cmpMode != 0))
                DrawSelectedAnnotation(selected);
        }
        if (selected != null && selected.sr != null && selected.sr.sprite != null)
            Loop(selRoot, new[] {
                new Vector3(selected.sr.bounds.min.x, selected.sr.bounds.min.y, 0f),
                new Vector3(selected.sr.bounds.max.x, selected.sr.bounds.min.y, 0f),
                new Vector3(selected.sr.bounds.max.x, selected.sr.bounds.max.y, 0f),
                new Vector3(selected.sr.bounds.min.x, selected.sr.bounds.max.y, 0f),
            }, new Color(1f, 0.4f, 0.75f, 0.55f), 0.005f, 70004);
    }

    private void DrawSelectedAnnotation(GalleryEntry e)
    {
        var pts = GroundWorldPoints(e);
        Loop(selRoot, MapPts(pts), new Color(0.1f, 0.9f, 1f, 1f), 0.013f, 70008);
        // 逻辑占地内接的 0..fw / 0..fh 区域（相对世界坐标）
        float lx0 = e.gx, ly0 = e.gy, lx1 = e.gx + e.fw, ly1 = e.gy + e.fh;
        if (!origView)
        {
            // 越界（红）：轮廓超出逻辑占地的四侧部分
            var poly = new List<Vector2>(pts);
            var outs = new List<List<Vector2>>
            {
                ClipHalf(poly, 1f, 0f, -lx1),
                ClipHalf(poly, -1f, 0f, lx0),
                ClipHalf(poly, 0f, 1f, -ly1),
                ClipHalf(poly, 0f, -1f, ly0),
            };
            foreach (var op in outs)
                if (op != null && op.Count >= 3 && PolyArea(op) > 0.0005f)
                    Loop(selRoot, MapPts(op.ToArray()), new Color(1f, 0.15f, 0.15f, 0.95f), 0.011f, 70009);
            // 未覆盖（黄）：占地格中心不在接地轮廓内
            var local = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++) local[i] = new Vector2(pts[i].x - e.gx, pts[i].y - e.gy);
            for (int dx = 0; dx < e.fw; dx++)
                for (int dy = 0; dy < e.fh; dy++)
                    if (!PointInPoly(local, dx + 0.5f, dy + 0.5f))
                        CellLoop(selRoot, e.gx + dx, e.gy + dy, new Color(1f, 0.85f, 0.1f, 0.95f), 0.009f, 70006);
        }
        // 接地中心（青十字）与目标占地中心（白/绿十字）
        float cu = 0f, cv = 0f, umin = float.MaxValue, umax = float.MinValue, vmin = float.MaxValue, vmax = float.MinValue;
        for (int i = 0; i < pts.Length; i++)
        {
            umin = Mathf.Min(umin, pts[i].x); umax = Mathf.Max(umax, pts[i].x);
            vmin = Mathf.Min(vmin, pts[i].y); vmax = Mathf.Max(vmax, pts[i].y);
        }
        cu = (umin + umax) * 0.5f; cv = (vmin + vmax) * 0.5f;
        Vector3 gc = W(cu, cv), tc = W(e.gx + e.fw * 0.5f, e.gy + e.fh * 0.5f);
        Cross(selRoot, gc, new Color(0.1f, 0.95f, 1f, 1f), 0.09f, 0.012f, 70010);
        Cross(selRoot, tc, new Color(1f, 1f, 1f, 1f), 0.07f, 0.012f, 70011);
    }

    private Vector3[] MapPts(Vector2[] mapPts)
    {
        var outp = new Vector3[mapPts.Length];
        for (int i = 0; i < mapPts.Length; i++) outp[i] = W(mapPts[i].x, mapPts[i].y);
        return outp;
    }

    private void Cross(Transform parent, Vector3 c, Color col, float r, float w, int order)
    {
        Loop(parent, new[] { c + new Vector3(-r, 0f, 0f), c + new Vector3(r, 0f, 0f) }, col, w, order, false);
        Loop(parent, new[] { c + new Vector3(0f, -r, 0f), c + new Vector3(0f, r, 0f) }, col, w, order, false);
    }

    private Vector3[] FootprintPts(int gx, int gy, int w, int h)
    {
        return new[] { W(gx, gy), W(gx + w, gy), W(gx + w, gy + h), W(gx, gy + h) };
    }

    private void CellLoop(Transform parent, int x, int y, Color c, float w, int order)
    {
        Loop(parent, new[] { W(x, y), W(x + 1, y), W(x + 1, y + 1), W(x, y + 1) }, c, w, order);
    }

    private void Loop(Transform parent, Vector3[] pts, Color c, float w, int order, bool closed = true)
    {
        R114InspectOverlay.AddLoop(parent, pts, c, w, order, closed);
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
        Vector2Int fp = R56Storefront.Footprint(selected.data, selected.state);
        selected.fw = fp.x; selected.fh = fp.y;
    }

    private void ApplyAllFits()
    {
        foreach (GalleryEntry e in entries)
        {
            if (e == null || e.go == null) continue;
            R114VisualFit fit = e.go.GetComponent<R114VisualFit>();
            if (fit != null) fit.ApplyNow();
        }
    }

    private void Update()
    {
        frame++;
        if (!built) return;
        if (frame < 5) CleanupScene();
        float dt = Time.unscaledDeltaTime;
        if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit(0);
        if (Input.GetKeyDown(KeyCode.G)) { gridOn = !gridOn; BuildGridLines(); }
        if (Input.GetKeyDown(KeyCode.B)) { annotOn = !annotOn; BuildGridLines(); }
        if (Input.GetKeyDown(KeyCode.O))
        {
            origView = !origView;
            R114VisualFit.InspectorOriginal = origView || (r1171 && cmpMode != 0);
            if (r1171 && cmpMode != 0) ApplyCmpAll(); else { ApplyAllFits(); BuildGridLines(); }
            Toast(origView ? "显示原画（未拟合）" : "显示修复后拟合");
        }
        if (r1171 && Input.GetKeyDown(KeyCode.N)) CycleCmp();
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
        if (m.y > Screen.height - 82f) return true;
        if (m.y < 168f) return true;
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
        if (e.sr != null) e.runtimeSprite = e.sr.sprite;
        ApplyCmpTo(e);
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
        selected.runtimeSprite = selected.sr != null ? selected.sr.sprite : selected.runtimeSprite;
        ApplyCmpTo(selected);
        BuildGridLines();
    }

    private R1171Entry Find1171(string id)
    {
        if (r1171Info == null || r1171Info.entries == null || string.IsNullOrEmpty(id)) return null;
        foreach (R1171Entry e in r1171Info.entries)
        {
            if (e.id == id) return e;
            if (id.StartsWith(e.id + "_", StringComparison.Ordinal)) return e;
        }
        return null;
    }

    private Sprite CmpSprite(string file, int mode)
    {
        if (string.IsNullOrEmpty(file)) return null;
        string key = (mode == 2 ? "old/" : "new/") + file;
        Sprite sp;
        if (cmpSprites.TryGetValue(key, out sp)) return sp;
        string path = Path.Combine(Application.streamingAssetsPath, "R1171", mode == 2 ? "old" : "new", file);
        if (!File.Exists(path)) return null;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        tex.wrapMode = TextureWrapMode.Clamp;
        sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 50f / 1200f), 100f, 0, SpriteMeshType.FullRect);
        sp.name = file;
        cmpSprites[key] = sp;
        return sp;
    }

    private Sprite CmpFor(GalleryEntry e, int mode)
    {
        R1171Entry info = Find1171(R114Catalog.DisplayId(e.item));
        if (info == null) return null;
        int o = e.state & 1;
        string f = mode == 2 ? (o == 1 ? info.old1 : info.old0) : (o == 1 ? info.new1 : info.new0);
        if (string.IsNullOrEmpty(f)) return null;
        if (mode == 1 && e.store != null && e.store.VariantCount > 1)
        {
            string vf = "flower_shop_v" + (e.state >> 1) + "_o" + o + ".png";
            if (File.Exists(Path.Combine(Application.streamingAssetsPath, "R1171", "new", vf))) f = vf;
        }
        return CmpSprite(f, mode);
    }

    private void ApplyCmpTo(GalleryEntry e)
    {
        if (!r1171 || e == null || e.sr == null) return;
        if (cmpMode == 0)
        {
            R114VisualFit.InspectorOriginal = origView;
            if (e.runtimeSprite != null) e.sr.sprite = e.runtimeSprite;
            R114VisualFit fit0 = e.go.GetComponent<R114VisualFit>();
            if (fit0 != null) fit0.ApplyNow();
            return;
        }
        R114VisualFit.InspectorOriginal = true;
        Sprite sp = CmpFor(e, cmpMode);
        if (sp != null) e.sr.sprite = sp;
    }

    private void ApplyCmpAll()
    {
        foreach (GalleryEntry e in entries) ApplyCmpTo(e);
        BuildGridLines();
    }

    private void CycleCmp()
    {
        cmpMode = (cmpMode + 1) % 3;
        ApplyCmpAll();
        Toast(cmpMode == 0 ? "对比: 运行时（当前已安装）" : cmpMode == 1 ? "对比: 新稿（R11.6.2-A，未拟合）" : "对比: 旧图（替换前基线）");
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
        GUI.DrawTexture(new Rect(0, 0, w, 56f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUIStyle sty = new GUIStyle(GUI.skin.button) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
        float x = 8f;
        for (int i = 0; i < CatKeys.Length; i++)
        {
            Color old = GUI.backgroundColor;
            GUI.backgroundColor = i == catIndex ? new Color(0.55f, 0.9f, 0.55f) : Color.white;
            if (GUI.Button(new Rect(x, 8f, 72f, 34f), CatLabels[i], sty)) { catIndex = i; BuildGallery(); }
            GUI.backgroundColor = old;
            x += 75f;
        }
        x += 6f;
        if (GUI.Button(new Rect(x, 8f, 82f, 34f), "Grid " + (gridOn ? "ON" : "OFF"), sty)) { gridOn = !gridOn; BuildGridLines(); }
        x += 85f;
        if (GUI.Button(new Rect(x, 8f, 84f, 34f), "Annot " + (annotOn ? "ON" : "OFF"), sty)) { annotOn = !annotOn; BuildGridLines(); }
        x += 87f;
        if (GUI.Button(new Rect(x, 8f, 92f, 34f), origView ? "View:原画" : "View:修复", sty))
        {
            origView = !origView; R114VisualFit.InspectorOriginal = origView; ApplyAllFits(); BuildGridLines();
        }
        x += 95f;
        if (GUI.Button(new Rect(x, 8f, 62f, 34f), "Rotate", sty)) RotateSelected();
        x += 65f;
        if (GUI.Button(new Rect(x, 8f, 62f, 34f), "Variant", sty)) VariantSelected();
        x += 65f;
        if (r1171)
        {
            if (GUI.Button(new Rect(x, 8f, 104f, 34f), cmpMode == 0 ? "Cmp:当前" : cmpMode == 1 ? "Cmp:新稿" : "Cmp:旧图", sty)) CycleCmp();
            x += 107f;
        }
        if (GUI.Button(new Rect(x, 8f, 46f, 34f), "Fit", sty)) FitView();
        x += 49f;
        if (GUI.Button(new Rect(x, 8f, 40f, 34f), "Z-", sty)) orthoGoal = Mathf.Min(20f, orthoGoal * 1.18f);
        x += 43f;
        if (GUI.Button(new Rect(x, 8f, 40f, 34f), "Z+", sty)) orthoGoal = Mathf.Max(0.35f, orthoGoal * 0.84f);
        x += 43f;
        if (GUI.Button(new Rect(x, 8f, 54f, 34f), "Quit", sty)) Application.Quit(0);

        GUI.Label(new Rect(10f, 46f, w - 20f, 22f),
            "LMB select | RMB/MMB or WASD pan | Wheel/Q/E zoom | F fit | G grid | B annot | O 原画/修复 | R rotate | V variant | Tab next | 1-8 category | Esc quit" + (r1171 ? " | N 新旧对比" : ""),
            new GUIStyle(GUI.skin.label) { fontSize = 12 });

        GUIStyle box = new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft, wordWrap = true };
        Rect pr = new Rect(8f, h - 164f, 640f, 158f);
        if (selected != null)
        {
            R114VisualFit.Entry e = selected.cfg;
            int orient = selected.state & 1;
            int variant = selected.state >> 1;
            float s = e != null ? (orient == 1 ? e.scale1 : e.scale) : 1f;
            float dx = e != null ? (orient == 1 ? e.dx1 : e.dx) : 0f;
            float dy = e != null ? (orient == 1 ? e.dy1 : e.dy) : 0f;
            float rawW = e != null ? (orient == 1 ? e.rawW1 : e.rawW) : 0f;
            float rawH = e != null ? (orient == 1 ? e.rawH1 : e.rawH) : 0f;
            float fw2 = e != null ? (orient == 1 ? e.fixedW1 : e.fixedW) : 0f;
            float fd2 = e != null ? (orient == 1 ? e.fixedD1 : e.fixedD) : 0f;
            float we = e != null ? (orient == 1 ? e.werr1 : e.werr) : 0f;
            float de = e != null ? (orient == 1 ? e.derr1 : e.derr) : 0f;
            float ce = e != null ? (orient == 1 ? e.centerErr1 : e.centerErr) : 0f;
            float ov = e != null ? (orient == 1 ? e.overflow1 : e.overflow) : 0f;
            float iou = e != null ? (orient == 1 ? e.iou1 : e.iou) : 0f;
            float iouMin = e != null ? (orient == 1 ? e.iouMin1 : e.iouMin) : 0f;
            string name = selected.data.buildingName ?? "";
            string info =
                "ID: " + R114Catalog.DisplayId(selected.item) + "  " + name + "  [" + selected.item.categoryLabel + "/" + selected.item.kind + "]\n" +
                "Status: " + (e != null ? e.status : "-") + "  Class: " + (e != null ? e.cls : "-") + "  Rule: " + (e != null ? e.rule : "-") + "  NeedsRedraw: " + (e != null && e.needsRedraw ? "YES" : "no") + "\n" +
                "Logical: " + selected.fw + "x" + selected.fh + "  Orientation: " + orient + "  Variant: " + variant + "  State: " + selected.state + "\n" +
                (e != null && e.cls != "placeholder"
                    ? "Raw ground: " + rawW.ToString("0.00") + "x" + rawH.ToString("0.00") + "  Fixed: " + fw2.ToString("0.00") + "x" + fd2.ToString("0.00") +
                      "  Err W/D: " + (we * 100f).ToString("0.0") + "%/" + (de * 100f).ToString("0.0") + "%  Center: " + ce.ToString("0.000") + "  Overflow: " + ov.ToString("0.000") + "  IoU: " + iou.ToString("0.000") + " (min " + iouMin.ToString("0.00") + ")\n" +
                      "Fit: scale " + s.ToString("0.###") + "  dx " + dx.ToString("0.####") + "  dy " + dy.ToString("0.####") + "  Confidence: " + e.confidence + "  Occlusion: " + e.occlusion + "\n" +
                      "Note: " + (e.needsRedraw ? "[待重绘] " : "") + e.overhangNote + (string.IsNullOrEmpty(e.note) ? "" : " | " + e.note)
                    : "占位菱形：正式资源缺失；已居中偏移。");
            GUI.Box(pr, info, box);
        }
        else
        {
            GUI.Box(pr, "Click a building to inspect (LMB).  Tab next item.\n" +
                "颜色: 绿=逻辑占地网格  青=独立标注真实接地轮廓  红=实际越界  黄=未覆盖(占地格中心不在轮廓内)  青十字=接地中心  白十字=目标占地中心\n" +
                "O/B 顶部按钮切换显示。\n" + (toastUntil > Time.unscaledTime ? toast : ""), box);
        }
        if (toastUntil > Time.unscaledTime && selected != null)
            GUI.Label(new Rect(12f, 70f, 600f, 24f), toast, new GUIStyle(GUI.skin.label) { fontSize = 14 });
        if (r1171 && selected != null)
        {
            R1171Entry ri = Find1171(R114Catalog.DisplayId(selected.item));
            if (ri != null)
            {
                float bx = Mathf.Max(8f, Mathf.Min(656f, w - 652f));
                string txt = "R11.7.1 建筑检查  对比: " + (cmpMode == 0 ? "当前运行时" : cmpMode == 1 ? "新稿(未拟合)" : "旧图") + "\n" +
                    "决策: " + ri.decision + "\n测量: " + ri.metrics + "\n说明: " + ri.summary;
                GUI.Box(new Rect(bx, h - 164f, Mathf.Min(632f, w - bx - 8f), 158f), txt, box);
            }
        }
    }
}
