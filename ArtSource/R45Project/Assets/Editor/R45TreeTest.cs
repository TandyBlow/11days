// R45 A5: import check and beauty shot for the Quaternius trees.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class R45TreeTest
{
    const string Trees = "Assets/R45/Content/Trees";
    const string ScenePath = "Assets/R45/Scenes/R45Lab.unity";

    [MenuItem("R45/A5 Tree Test")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var old = GameObject.Find("[R45TreeTest]");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("[R45TreeTest]");

        var defs = new[]
        {
            new TreeDef("NormalTree_1", "NormalTree_Bark_1k", "NormalTree_Leaves", 0f),
            new TreeDef("NormalTree_2", "NormalTree_Bark_1k", "NormalTree_Leaves", 0f),
            new TreeDef("NormalTree_3", "NormalTree_Bark_1k", "NormalTree_Leaves", 0f),
            new TreeDef("BirchTree_1", "BirchTree_Bark_1k", "BirchTree_Leaves", 0f),
            new TreeDef("MapleTree_1", "MapleTree_Bark_1k", "MapleTree_Leaves", 0f),
        };

        for (int i = 0; i < defs.Length; i++)
        {
            var d = defs[i];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Trees + "/" + d.name + ".fbx");
            if (prefab == null) { Debug.LogError("[R45Tree] missing " + d.name); continue; }
            var go = Object.Instantiate(prefab, root.transform);
            go.name = d.name;
            Debug.Log("[R45Tree] " + d.name + " preRot=" + go.transform.localEulerAngles);
            go.transform.rotation = Quaternion.Euler(d.rotX, 0f, 0f);
            Physics.SyncTransforms();

            var bark = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = d.name + "_Bark" };
            bark.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Trees + "/" + d.bark + ".png"));
            bark.SetFloat("_Smoothness", 0.1f);
            var leaves = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = d.name + "_Leaves" };
            leaves.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Trees + "/" + d.leaf + ".png"));
            leaves.SetColor("_BaseColor", Color.white);
            leaves.SetFloat("_Smoothness", 0.05f);
            leaves.SetFloat("_AlphaClip", 1f);
            leaves.SetFloat("_Cutoff", 0.5f);
            leaves.EnableKeyword("_ALPHATEST_ON");
            leaves.renderQueue = 2450;

            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                var slots = "";
                for (int k = 0; k < ms.Length; k++)
                {
                    string mn = ms[k] != null ? ms[k].name : "null";
                    slots += (k > 0 ? "," : "") + mn;
                    string low = mn.ToLowerInvariant();
                    ms[k] = (low.Contains("leaf") || low.Contains("leaves")) ? leaves : bark;
                }
                r.sharedMaterials = ms;
                Debug.Log("[R45Tree] " + d.name + " slots=" + slots);
            }

            var b = MeshBounds(go);
            float height = Mathf.Max(b.size.y, 1e-3f);
            float scale = 3f / height;
            go.transform.localScale = Vector3.one * scale;
            b = MeshBounds(go);
            go.transform.position = new Vector3(-9f + i * 4.5f, -b.min.y, 0f);
            Debug.Log("[R45Tree] " + d.name + " scaledBounds=" + b.size + " scale=" + scale.ToString("F2"));
        }

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "TreeGround";
        ground.transform.position = new Vector3(0f, -0.01f, 0f);
        ground.transform.localScale = new Vector3(10f, 1f, 10f);
        var gm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        gm.SetColor("_BaseColor", new Color(0.36f, 0.42f, 0.24f));
        ground.GetComponent<Renderer>().sharedMaterial = gm;
        Object.DestroyImmediate(ground.GetComponent<Collider>());
        ground.transform.SetParent(root.transform, true);

        var sun = Object.FindObjectOfType<Light>();
        if (sun == null)
        {
            var sunGo = new GameObject("TreeSun");
            sun = sunGo.AddComponent<Light>();
            sunGo.transform.SetParent(root.transform, true);
        }
        sun.type = LightType.Directional;
        sun.intensity = 1.1f;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.transform.rotation = Quaternion.Euler(35f, -25f, 0f);
        sun.shadows = LightShadows.Soft;
        var probe = new SphericalHarmonicsL2();
        probe.AddAmbientLight(new Color(0.30f, 0.33f, 0.28f));
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.33f, 0.28f);
        RenderSettings.ambientProbe = probe;

        var cam = Camera.main;
        if (cam == null) cam = Object.FindObjectOfType<Camera>();
        if (cam == null)
        {
            var camGo = new GameObject("TreeCam");
            cam = camGo.AddComponent<Camera>();
            camGo.transform.SetParent(root.transform, true);
        }
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.orthographic = true;
        cam.transform.rotation = Quaternion.identity;
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../ArtSource/R45Evidence/A5"));
        Directory.CreateDirectory(outDir);

        cam.transform.position = new Vector3(0f, 6f, -40f);
        cam.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
        cam.orthographicSize = 5.5f;
        cam.Render();
        Save(rt, Path.Combine(outDir, "a5_trees_line.png"));

        cam.transform.position = new Vector3(-9f, 5.5f, -40f);
        cam.orthographicSize = 2.2f;
        cam.Render();
        Save(rt, Path.Combine(outDir, "a5_tree_close.png"));

        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Debug.Log("[R45Tree] wrote " + outDir);
    }

    static Bounds MeshBounds(GameObject go)
    {
        Bounds b = default;
        bool any = false;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = mf.sharedMesh;
            if (mesh == null) continue;
            var m = mf.transform.localToWorldMatrix;
            foreach (var v in mesh.vertices)
            {
                var p = m.MultiplyPoint3x4(v);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return any ? b : new Bounds(go.transform.position, Vector3.zero);
    }

    static void Save(RenderTexture rt, string path)
    {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = prev;
    }

    class TreeDef
    {
        public string name, bark, leaf; public float rotX;
        public TreeDef(string n, string b, string l, float r) { name = n; bark = b; leaf = l; rotX = r; }
    }
}
