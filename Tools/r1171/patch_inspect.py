# -*- coding: utf-8 -*-
"""R11.7.1: add old/new comparison mode (-r1171inspect) to R114InspectMode.cs."""
from pathlib import Path

p = Path(__file__).resolve().parents[2] / "Assets/Scripts/R114/R114InspectMode.cs"
s = p.read_text(encoding="utf-8")


def rep(a, b):
    global s
    assert a in s, a[:70]
    s = s.replace(a, b, 1)


rep('''        public int logicalW, logicalH;
    }''', '''        public int logicalW, logicalH;
        public Sprite runtimeSprite;
    }

    [Serializable]
    private class R1171Entry { public string id, name, decision, summary, metrics, new0, old0, new1, old1; }

    [Serializable]
    private class R1171Info { public R1171Entry[] entries; }''')
rep('''    private string toast = "";
    private float toastUntil;
''', '''    private string toast = "";
    private float toastUntil;
    private static bool r1171;
    private int cmpMode;
    private R1171Info r1171Info;
    private readonly Dictionary<string, Sprite> cmpSprites = new Dictionary<string, Sprite>();
''')
rep('''        if (Array.IndexOf(args, "-r114inspect") < 0 && Array.IndexOf(args, "-r115inspect") < 0) return;
        if (FindObjectOfType<R114InspectMode>() != null) return;
        var root = new GameObject("[R114Inspector]");
        DontDestroyOnLoad(root);
        root.AddComponent<R114InspectMode>().Init();''', '''        bool is1171 = Array.IndexOf(args, "-r1171inspect") >= 0;
        if (Array.IndexOf(args, "-r114inspect") < 0 && Array.IndexOf(args, "-r115inspect") < 0 && !is1171) return;
        if (FindObjectOfType<R114InspectMode>() != null) return;
        r1171 = is1171;
        var root = new GameObject("[R114Inspector]");
        DontDestroyOnLoad(root);
        root.AddComponent<R114InspectMode>().Init();''')
rep('''        selRoot = new GameObject("R114Sel").transform;
        selRoot.SetParent(transform, false);
        BuildGallery();''', '''        selRoot = new GameObject("R114Sel").transform;
        selRoot.SetParent(transform, false);
        if (r1171)
        {
            TextAsset ta = Resources.Load<TextAsset>("R1171/inspect");
            if (ta != null) r1171Info = JsonUtility.FromJson<R1171Info>(ta.text);
        }
        BuildGallery();''')
rep('''            if (!Matches(it, key)) continue;
            BuildingData data = R114Catalog.DataFor(it);''', '''            if (!Matches(it, key)) continue;
            if (r1171 && Find1171(R114Catalog.DisplayId(it)) == null) continue;
            BuildingData data = R114Catalog.DataFor(it);''')
rep('''            ge.state = state;
            entries.Add(ge);
        }
        BuildGridLines();''', '''            ge.state = state;
            ge.runtimeSprite = ge.sr != null ? ge.sr.sprite : null;
            entries.Add(ge);
            if (r1171 && cmpMode != 0) ApplyCmpTo(ge);
        }
        BuildGridLines();''')
rep('''            if (annotOn && e.cfg != null && e.cfg.cls != "placeholder")''',
    '''            if (annotOn && e.cfg != null && e.cfg.cls != "placeholder" && !(r1171 && cmpMode != 0))''')
rep('''            if (annotOn && selected.cfg != null)
                DrawSelectedAnnotation(selected);''', '''            if (annotOn && selected.cfg != null && !(r1171 && cmpMode != 0))
                DrawSelectedAnnotation(selected);''')
rep('''        if (Input.GetKeyDown(KeyCode.O))
        {
            origView = !origView;
            R114VisualFit.InspectorOriginal = origView;
            ApplyAllFits();
            BuildGridLines();
            Toast(origView ? "显示原画（未拟合）" : "显示修复后拟合");
        }''', '''        if (Input.GetKeyDown(KeyCode.O))
        {
            origView = !origView;
            R114VisualFit.InspectorOriginal = origView || (r1171 && cmpMode != 0);
            if (r1171 && cmpMode != 0) ApplyCmpAll(); else { ApplyAllFits(); BuildGridLines(); }
            Toast(origView ? "显示原画（未拟合）" : "显示修复后拟合");
        }
        if (r1171 && Input.GetKeyDown(KeyCode.N)) CycleCmp();''')
rep('''        R114VisualFit fit = e.go != null ? e.go.GetComponent<R114VisualFit>() : null;
        if (fit != null) fit.ApplyNow();
    }

    private void VariantSelected()''', '''        R114VisualFit fit = e.go != null ? e.go.GetComponent<R114VisualFit>() : null;
        if (fit != null) fit.ApplyNow();
        if (e.sr != null) e.runtimeSprite = e.sr.sprite;
        ApplyCmpTo(e);
    }

    private void VariantSelected()''')
rep('''        R114VisualFit fit = selected.go.GetComponent<R114VisualFit>();
        if (fit != null) fit.ApplyNow();
        BuildGridLines();
    }''', '''        R114VisualFit fit = selected.go.GetComponent<R114VisualFit>();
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
    }''')
rep('''        if (GUI.Button(new Rect(x, 8f, 62f, 34f), "Variant", sty)) VariantSelected();
        x += 65f;''', '''        if (GUI.Button(new Rect(x, 8f, 62f, 34f), "Variant", sty)) VariantSelected();
        x += 65f;
        if (r1171)
        {
            if (GUI.Button(new Rect(x, 8f, 104f, 34f), cmpMode == 0 ? "Cmp:当前" : cmpMode == 1 ? "Cmp:新稿" : "Cmp:旧图", sty)) CycleCmp();
            x += 107f;
        }''')
rep('''"LMB select | RMB/MMB or WASD pan | Wheel/Q/E zoom | F fit | G grid | B annot | O 原画/修复 | R rotate | V variant | Tab next | 1-8 category | Esc quit"''',
    '''"LMB select | RMB/MMB or WASD pan | Wheel/Q/E zoom | F fit | G grid | B annot | O 原画/修复 | R rotate | V variant | Tab next | 1-8 category | Esc quit" + (r1171 ? " | N 新旧对比" : "")''')
rep('''        if (toastUntil > Time.unscaledTime && selected != null)
            GUI.Label(new Rect(12f, 70f, 600f, 24f), toast, new GUIStyle(GUI.skin.label) { fontSize = 14 });''', '''        if (toastUntil > Time.unscaledTime && selected != null)
            GUI.Label(new Rect(12f, 70f, 600f, 24f), toast, new GUIStyle(GUI.skin.label) { fontSize = 14 });
        if (r1171 && selected != null)
        {
            R1171Entry ri = Find1171(R114Catalog.DisplayId(selected.item));
            if (ri != null)
            {
                float bx = Mathf.Max(8f, Mathf.Min(656f, w - 652f));
                string txt = "R11.7.1 建筑检查  对比: " + (cmpMode == 0 ? "当前运行时" : cmpMode == 1 ? "新稿(未拟合)" : "旧图") + "\\n" +
                    "决策: " + ri.decision + "\\n测量: " + ri.metrics + "\\n说明: " + ri.summary;
                GUI.Box(new Rect(bx, h - 164f, Mathf.Min(632f, w - bx - 8f), 158f), txt, box);
            }
        }''')
p.write_text(s, encoding="utf-8")
print("patched", s.count("r1171"))
