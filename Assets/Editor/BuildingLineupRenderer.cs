using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// 建筑陈列与一致性诊断：同比例、同背景、原始贴图。
public static class BuildingLineupRenderer
{
    private const string DbPath = "Assets/Resources/BuildingDatabase.asset";
    private const string PngPath = "_simshots/lineup/round31_lineup.png";
    private const string MdPath = "docs/ROUND31-LINEUP.md";
    private const int Columns = 6;
    private const float PixelsPerWorld = 450f;
    private const int PadPx = 16;
    private const int MarginPx = 24;
    private static readonly Color Background = new Color(0.5f, 0.5f, 0.5f, 1f);
    private static readonly BuildingType[] TypeOrder =
    {
        BuildingType.Residential, BuildingType.Commercial, BuildingType.Decoration,
        BuildingType.Farmland, BuildingType.Road
    };

    public class Entry
    {
        public BuildingData data;
        public Sprite sprite;
        public Vector3 scale;
        public float w, h, below, above;
        public int row, col;
        public float xPx, baselinePx;
    }

    private class Layout
    {
        public List<Entry> entries;
        public float ppu;
        public int width, height;
        public int cellW;
        public int[] rowH;
    }

    [MenuItem("游戏工具 (Game Tools)/建筑陈列与诊断 (Building Lineup)", false, 40)]
    private static void OpenWindow()
    {
        var w = EditorWindow.GetWindow<BuildingLineupWindow>(false, "建筑陈列");
        w.minSize = new Vector2(900, 600);
        w.Show();
    }

    [MenuItem("游戏工具 (Game Tools)/建筑陈列与诊断 (Building Lineup)/导出 PNG + 图例", false, 41)]
    public static void Export()
    {
        List<Entry> entries = LoadEntries();
        Layout layout = BuildLayout(entries, PixelsPerWorld);
        if (layout == null) return;
        Texture2D tex = Render(layout);
        if (tex == null) return;
        Save(tex, layout);
        UnityEngine.Object.DestroyImmediate(tex);
    }

    public static Texture2D BuildPreview()
    {
        Layout layout = BuildLayout(LoadEntries(), PixelsPerWorld);
        return layout != null ? Render(layout) : null;
    }

    public static List<Entry> LoadEntries()
    {
        var db = AssetDatabase.LoadAssetAtPath<BuildingDatabase>(DbPath);
        if (db == null || db.allBuildings == null)
        {
            Debug.LogError("[Lineup] 找不到 BuildingDatabase");
            return null;
        }
        var list = new List<Entry>();
        foreach (BuildingData data in db.allBuildings)
        {
            if (data == null) continue;
            SpriteRenderer sr = MainRenderer(data.prefab);
            var e = new Entry { data = data, scale = Vector3.one };
            if (sr != null && sr.sprite != null)
            {
                e.sprite = sr.sprite;
                e.scale = sr.transform.lossyScale;
            }
            else
            {
                Debug.LogWarning("[Lineup] 缺少贴图: " + data.name);
            }
            list.Add(e);
        }
        return list.OrderBy(e => Array.IndexOf(TypeOrder, e.data.buildingType))
            .ThenBy(e => e.data.name, StringComparer.Ordinal).ToList();
    }

    private static SpriteRenderer MainRenderer(GameObject prefab)
    {
        if (prefab == null) return null;
        var root = prefab.GetComponent<SpriteRenderer>();
        if (root != null && root.sprite != null) return root;
        foreach (var sr in prefab.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.gameObject.name != "InteractionBubble" && sr.sprite != null) return sr;
        return null;
    }

    private static Layout BuildLayout(List<Entry> entries, float ppu)
    {
        if (entries == null || entries.Count == 0) return null;
        var layout = new Layout { entries = entries, ppu = ppu };
        foreach (var e in entries)
        {
            if (e.sprite == null)
            {
                e.w = e.h = 128f; e.below = e.above = 64f;
                continue;
            }
            float sx = Mathf.Abs(e.scale.x);
            float sy = Mathf.Abs(e.scale.y);
            e.w = e.sprite.bounds.size.x * sx * ppu;
            e.h = e.sprite.bounds.size.y * sy * ppu;
            e.below = -e.sprite.bounds.min.y * sy * ppu;
            e.above = e.sprite.bounds.max.y * sy * ppu;
        }
        layout.cellW = Mathf.CeilToInt(entries.Max(e => e.w)) + PadPx * 2;
        int rows = (entries.Count + Columns - 1) / Columns;
        layout.rowH = new int[rows];
        for (int r = 0; r < rows; r++)
        {
            var row = entries.Skip(r * Columns).Take(Columns).ToList();
            layout.rowH[r] = Mathf.CeilToInt(row.Max(e => e.below) + row.Max(e => e.above)) + PadPx * 2;
        }
        layout.width = MarginPx * 2 + Columns * layout.cellW;
        layout.height = MarginPx * 2 + layout.rowH.Sum();
        int maxDim = Mathf.Min(8192, SystemInfo.maxTextureSize);
        if (layout.width > maxDim || layout.height > maxDim)
        {
            float k = maxDim / (float)Mathf.Max(layout.width, layout.height) * 0.98f;
            Debug.LogWarning("[Lineup] 尺寸超限，缩放到 " + k.ToString("0.00"));
            return BuildLayout(entries, ppu * k);
        }

        int yCursor = layout.height - MarginPx;
        for (int r = 0; r < rows; r++)
        {
            int rowTop = yCursor;
            int rowBottom = rowTop - layout.rowH[r];
            var row = entries.Skip(r * Columns).Take(Columns).ToList();
            float baseline = rowBottom + PadPx + row.Max(e => e.below);
            for (int c = 0; c < row.Count; c++)
            {
                var e = row[c];
                e.row = r;
                e.col = c;
                e.baselinePx = baseline;
                float centerOffset = e.sprite != null
                    ? e.sprite.bounds.center.x * Mathf.Abs(e.scale.x) * ppu : 0f;
                e.xPx = MarginPx + c * layout.cellW + layout.cellW * 0.5f - centerOffset;
            }
            yCursor = rowBottom;
        }
        return layout;
    }

    private static Texture2D Render(Layout layout)
    {
        // 临时场景不参与相机渲染，改放活跃场景远原点
        var origin = new Vector3(10000f, 10000f, 0f);
        RenderTexture rt = null;
        GameObject camGo = null;
        var temps = new List<GameObject>();
        try
        {
            camGo = new GameObject("LineupCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = layout.height / (2f * layout.ppu);
            cam.transform.position = origin + new Vector3(layout.width / (2f * layout.ppu),
                layout.height / (2f * layout.ppu), -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.enabled = true;

            foreach (var e in layout.entries)
            {
                if (e.sprite == null) continue;
                var go = new GameObject("B_" + e.data.name) { hideFlags = HideFlags.HideAndDontSave };
                temps.Add(go);
                go.transform.position = origin + new Vector3(e.xPx / layout.ppu, e.baselinePx / layout.ppu, 0f);
                go.transform.localScale = e.scale;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = e.sprite;
            }

            rt = new RenderTexture(layout.width, layout.height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(layout.width, layout.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, layout.width, layout.height), 0, 0);
            tex.Apply();
            return tex;
        }
        catch (Exception ex)
        {
            Debug.LogError("[Lineup] 渲染失败: " + ex.Message);
            return null;
        }
        finally
        {
            RenderTexture.active = null;
            if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            foreach (var go in temps) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            if (camGo != null) UnityEngine.Object.DestroyImmediate(camGo);
        }
    }

    private static void Save(Texture2D tex, Layout layout)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PngPath) ?? ".");
        File.WriteAllBytes(PngPath, tex.EncodeToPNG());
        Directory.CreateDirectory(Path.GetDirectoryName(MdPath) ?? ".");
        File.WriteAllText(MdPath, BuildLegend(layout), new UTF8Encoding(false));
        Debug.Log($"[Lineup] {layout.width}x{layout.height}, {layout.entries.Count} 条 -> {PngPath} / {MdPath}");
    }

    private static string BuildLegend(Layout layout)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Round 31 建筑陈列与诊断");
        sb.AppendLine();
        sb.AppendLine("> 由 `游戏工具 (Game Tools)/建筑陈列与诊断` 导出。贴图为原始 unlit 渲染，不含描边、接地影、路肩、气泡与摆动，用于核对屋顶斜率、墙面朝向、窗户比例与烘焙光源方向。");
        sb.AppendLine();
        sb.AppendLine("![lineup](../_simshots/lineup/round31_lineup.png)");
        sb.AppendLine();
        sb.AppendLine($"- 画布：{layout.width}×{layout.height}px；每行 {Columns} 个，行主序编号");
        sb.AppendLine("- 比例：450 px/世界单位；缩放取 prefab SpriteRenderer 的 lossyScale");
        sb.AppendLine("- 数据源：`Assets/Resources/BuildingDatabase.asset`");
        sb.AppendLine();
        sb.AppendLine("## 图例");
        sb.AppendLine();
        sb.AppendLine("| # | 资产 | 名称 | 类型 | 占地 | 解锁日 | Prefab | Sprite | 世界尺寸 |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        for (int i = 0; i < layout.entries.Count; i++)
        {
            Entry e = layout.entries[i];
            var d = e.data;
            string world = e.sprite != null
                ? $"{e.sprite.bounds.size.x * Mathf.Abs(e.scale.x):0.00}×{e.sprite.bounds.size.y * Mathf.Abs(e.scale.y):0.00}"
                : "-";
            sb.AppendLine($"| {i + 1} | {d.name} | {Esc(d.buildingName)} | {TypeLabel(d.buildingType)} | {d.width}×{d.height} | {d.unlockDay} | {Path.GetFileName(AssetDatabase.GetAssetPath(d.prefab))} | {Path.GetFileName(AssetDatabase.GetAssetPath(e.sprite))} | {world} |");
        }
        sb.AppendLine();
        sb.AppendLine("## 逐栋诊断");
        sb.AppendLine();
        sb.AppendLine("| # | 名称 | 屋顶斜率 | 墙面朝向 | 窗户比例 | 光源方向 | 描边粗细 | 接触影方向 | 备注 |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        for (int i = 0; i < layout.entries.Count; i++)
        {
            Entry e = layout.entries[i];
            sb.AppendLine($"| {i + 1} | {Esc(e.data.buildingName)} | ☐ | ☐ | ☐ | ☐ | ☐ | ☐ | |");
        }
        sb.AppendLine();
        sb.AppendLine("## 已知限制");
        sb.AppendLine();
        sb.AppendLine("- 只画 prefab 默认贴图：农田三态、道路 16 邻接 mask、真建筑 `_True`（运行时克隆、共用贴图）不单列。");
        sb.AppendLine("- 描边与接地影是运行时全局效果，本图不可见；如需逐栋核对，需另出游戏观感图。");
        sb.AppendLine("- 海洋之心（Decoration_03）按特殊替换照常列入。");
        return sb.ToString();
    }

    private static string Esc(string s) => (s ?? "").Replace("|", "\\|");

    private static string TypeLabel(BuildingType t)
    {
        switch (t)
        {
            case BuildingType.Residential: return "住宅";
            case BuildingType.Farmland: return "农田";
            case BuildingType.Commercial: return "商业";
            case BuildingType.Decoration: return "装饰";
            default: return "道路";
        }
    }
}

/// 陈列预览窗口：缩放查看 + 导出。
public class BuildingLineupWindow : EditorWindow
{
    private Texture2D preview;
    private List<BuildingLineupRenderer.Entry> entries;
    private Vector2 scroll;

    private void OnEnable() { Rebuild(); }

    private void OnDisable()
    {
        if (preview != null) DestroyImmediate(preview);
        preview = null;
    }

    private void Rebuild()
    {
        if (preview != null) DestroyImmediate(preview);
        preview = BuildingLineupRenderer.BuildPreview();
        entries = BuildingLineupRenderer.LoadEntries();
        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("重新生成")) Rebuild();
        if (GUILayout.Button("保存 PNG + 图例")) BuildingLineupRenderer.Export();
        EditorGUILayout.EndHorizontal();

        if (preview != null)
        {
            float w = position.width - 24f;
            float h = preview.height * (w / preview.width);
            scroll = EditorGUILayout.BeginScrollView(scroll,
                GUILayout.Height(Mathf.Min(h, position.height - 160f)));
            EditorGUI.DrawPreviewTexture(new Rect(0f, 0f, w, h), preview, null, ScaleMode.ScaleToFit);
            EditorGUILayout.Space(h + 8f);
            EditorGUILayout.EndScrollView();
        }
        if (entries != null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                EditorGUILayout.LabelField($"{i + 1}. {e.data.name} — {e.data.buildingName} [{e.data.buildingType}]");
            }
        }
    }
}
