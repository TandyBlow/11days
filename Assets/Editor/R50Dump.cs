using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class R50Dump
{
    public static void Dump()
    {
        EditorSceneManager.OpenScene("Assets/StrataShowcase/IslandStageR49B.unity", OpenSceneMode.Single);
        var anchor = new Vector3(0.60f, 0.75f, -4.01f);
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
        {
            var p = t.position;
            if (Vector3.Distance(new Vector3(p.x, anchor.y, p.z), new Vector3(anchor.x, anchor.y, anchor.z)) < 9f)
            {
                var sr = t.GetComponent<SpriteRenderer>();
                var mr = t.GetComponent<MeshRenderer>();
                Debug.Log($"R50 NEAR {t.name} pos={p} parent={(t.parent ? t.parent.name : "-")} sr={(sr ? sr.sprite ? sr.sprite.name : "null" : "-")} mr={(mr ? mr.name : "-")}");
            }
        }
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            Debug.Log($"R50 ROOT {root.name} active={root.activeSelf}");
        }
        EditorApplication.Exit(0);
    }
}
