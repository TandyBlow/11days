// PrologueR2Tools.cs
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class PrologueR2Tools
{
    [MenuItem("Tools/十一日/导出 R2 场景信息")]
    public static void DumpSceneInfo()
    {
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../_simshots/prologue/r2"));
        Directory.CreateDirectory(outDir);
        var sb = new StringBuilder();
        DumpOpenScene("SampleScene", "Assets/Scenes/SampleScene.unity", sb);
        DumpOpenScene("Prologue", "Assets/Scenes/Prologue.unity", sb);
        DumpOpenScene("MainMenu_Waterline", "Assets/Scenes/MainMenu_Waterline.unity", sb);
        File.WriteAllText(Path.Combine(outDir, "scene_dump.txt"), sb.ToString(), Encoding.UTF8);
        Debug.Log("[PrologueR2Tools] dump ok -> " + Path.Combine(outDir, "scene_dump.txt"));
        EditorApplication.Exit(0);
    }

    private static void DumpOpenScene(string label, string path, StringBuilder sb)
    {
        sb.AppendLine("==================== " + label + " (" + path + ") ====================");
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            sb.AppendLine("[ROOT] " + root.name + " active=" + root.activeSelf);
            DumpRec(root.transform, 1, sb, 5);
        }
    }

    private static void DumpRec(Transform t, int depth, StringBuilder sb, int maxDepth)
    {
        var rt = t as RectTransform;
        string info = "";
        if (rt != null)
        {
            info += $" rect={rt.rect.x:F0},{rt.rect.y:F0},{rt.rect.width:F0},{rt.rect.height:F0} anchor={rt.anchorMin.x:F2},{rt.anchorMin.y:F2}->{rt.anchorMax.x:F2},{rt.anchorMax.y:F2} pivot={rt.pivot.x:F2},{rt.pivot.y:F2} pos={rt.anchoredPosition.x:F0},{rt.anchoredPosition.y:F0}";
        }
        info += $" localPos={t.localPosition.x:F2},{t.localPosition.y:F2},{t.localPosition.z:F2} scale={t.localScale.x:F2},{t.localScale.y:F2}";
        var text = t.GetComponent<TMPro.TextMeshProUGUI>();
        if (text != null)
        {
            info += $" TMP='{text.text}' size={text.fontSize:F0} color={text.color} font={(text.font != null ? text.font.name : "null")}";
        }
        var img = t.GetComponent<Image>();
        if (img != null)
        {
            info += $" IMG sprite={(img.sprite != null ? img.sprite.name : "null")} color={img.color} raycast={img.raycastTarget} mat={(img.material != null ? img.material.shader.name : "null")}";
        }
        var raw = t.GetComponent<RawImage>();
        if (raw != null)
        {
            info += $" RAW tex={(raw.texture != null ? raw.texture.name : "null")} mat={(raw.material != null ? raw.material.shader.name : "null")}";
        }
        var canvas = t.GetComponent<Canvas>();
        if (canvas != null)
        {
            info += $" CANVAS mode={canvas.renderMode} order={canvas.sortingOrder} cam={(canvas.worldCamera != null ? canvas.worldCamera.name : "null")}";
        }
        var scaler = t.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            info += $" SCALER mode={scaler.uiScaleMode} ref={scaler.referenceResolution} match={scaler.matchWidthOrHeight}";
        }
        var comps = t.GetComponents<Component>();
        var names = new StringBuilder();
        foreach (var c in comps)
        {
            if (c == null) continue;
            string n = c.GetType().Name;
            if (n == "Transform" || n == "RectTransform" || n == "CanvasRenderer" || n == "Image" || n == "RawImage" || n == "TextMeshProUGUI" || n == "Canvas" || n == "CanvasScaler") continue;
            names.Append(n).Append(',');
        }
        if (names.Length > 0) info += " comps=" + names.ToString().TrimEnd(',');
        sb.AppendLine(new string(' ', depth * 2) + "- " + t.name + (t.gameObject.activeSelf ? "" : " [inactive]") + info);
        if (depth >= maxDepth)
        {
            if (t.childCount > 0) sb.AppendLine(new string(' ', depth * 2 + 2) + "... (" + t.childCount + " children)");
            return;
        }
        for (int i = 0; i < t.childCount; i++) DumpRec(t.GetChild(i), depth + 1, sb, maxDepth);
    }
}
