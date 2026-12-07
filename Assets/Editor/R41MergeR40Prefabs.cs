// R41: bake the 647-renderer R40 FBX assets into merged per-material prefabs.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class R41MergeR40Prefabs
{
    private static readonly string[] Names = { "hut", "shop", "bungalow", "tower" };
    private const string Root = "Assets/Resources/R40Npr";
    private const string OutDir = Root + "/merged";

    [MenuItem("Tools/R41/Merge R40 Prefabs")]
    public static void MergeAll()
    {
        Directory.CreateDirectory(OutDir);
        AssetDatabase.Refresh();
        foreach (string name in Names) Merge(name);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[R41Merge] done");
    }

    private static void SortTrianglesBackToFront(Mesh mesh)
    {
        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.triangles;
        int count = tris.Length / 3;
        if (count == 0) return;
        var depth = new float[count];
        var order = new int[count];
        for (int i = 0; i < count; i++)
        {
            order[i] = i;
            depth[i] = (verts[tris[i * 3]].z + verts[tris[i * 3 + 1]].z + verts[tris[i * 3 + 2]].z) / 3f;
        }
        System.Array.Sort(order, (a, b) => depth[b].CompareTo(depth[a]));
        var sorted = new int[tris.Length];
        for (int i = 0; i < count; i++)
        {
            int src = order[i] * 3;
            sorted[i * 3] = tris[src];
            sorted[i * 3 + 1] = tris[src + 1];
            sorted[i * 3 + 2] = tris[src + 2];
        }
        mesh.triangles = sorted;
    }

    private static void Merge(string name)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{name}.fbx");
        if (fbx == null) { Debug.LogError("[R41Merge] missing " + name); return; }
        var inst = Object.Instantiate(fbx);
        inst.name = name + "_src";
        var groups = new Dictionary<string, List<MeshFilter>>();
        var mats = new Dictionary<string, Material>();
        var sourceMeshes = inst.GetComponentsInChildren<MeshFilter>(true);
        int before = 0;
        foreach (var mf in sourceMeshes)
        {
            if (mf.sharedMesh == null) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) continue;
            before++;
            string key = "paint";
            Material m = mr.sharedMaterial;
            string mn = m != null ? m.name.ToLowerInvariant() : "";
            if (mn.Contains("glass")) key = "glass";
            else if (mn.Contains("flag")) key = "flag";
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<MeshFilter>();
            list.Add(mf);
            if (!mats.ContainsKey(key)) mats[key] = m;
        }

        var prefabRoot = new GameObject(name + "_merged");
        int after = 0;
        foreach (var pair in groups)
        {
            var combines = new List<CombineInstance>();
            foreach (var mf in pair.Value)
            {
                Mesh mesh = mf.sharedMesh;
                if (!mesh.isReadable) continue;
                if (!mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
                {
                    var copy = Object.Instantiate(mesh);
                    copy.name = mesh.name + "_uv0";
                    copy.uv = new Vector2[copy.vertexCount];
                    mesh = copy;
                }
                combines.Add(new CombineInstance
                {
                    mesh = mesh,
                    transform = inst.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix
                });
            }
            if (combines.Count == 0) continue;
            var combined = new Mesh { name = $"{name}_{pair.Key}" };
            combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.CombineMeshes(combines.ToArray(), true, true);
            SortTrianglesBackToFront(combined);
            combined.RecalculateBounds();
            string meshPath = $"{OutDir}/{name}_{pair.Key}.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(combined, meshPath);

            var go = new GameObject(pair.Key);
            go.transform.SetParent(prefabRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = combined;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mats[pair.Key];
            mr.sortingLayerName = "Building";
            after++;
        }

        foreach (var t in inst.GetComponentsInChildren<Transform>(true))
        {
            if (t == inst.transform || !t.name.StartsWith("Anchor")) continue;
            var anchor = new GameObject(t.name);
            anchor.transform.SetParent(prefabRoot.transform, false);
            anchor.transform.localPosition = t.localPosition;
            anchor.transform.localRotation = t.localRotation;
            anchor.transform.localScale = t.localScale;
        }

        string prefabPath = $"{OutDir}/{name}_merged.prefab";
        AssetDatabase.DeleteAsset(prefabPath);
        PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
        Object.DestroyImmediate(prefabRoot);
        Object.DestroyImmediate(inst);
        Debug.Log($"[R41Merge] {name}: {before} renderers -> {after}");
    }
}
