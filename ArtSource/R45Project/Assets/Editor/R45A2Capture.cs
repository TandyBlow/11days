// R45 A2: reproduce TxN/Acerola Kuwahara on URP 14 (sources in Assets/R45/Scripts/Kuwahara).
// Setup adds the renderer feature; the capture drives its parameters directly (no volume stack).
using System.IO;
using KuwaharaURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class R45A2Capture
{
    const string Content = "Assets/R45/Content";
    const string ScenePath = "Assets/R45/Scenes/R45Lab.unity";
    const string RendererPath = "Assets/R45/Settings/R45Renderer.asset";

    [MenuItem("R45/A2 Setup")]
    public static void Setup()
    {
        var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
        if (data == null) { Debug.LogError("[R45A2] renderer data missing: " + RendererPath); return; }
        foreach (var f in data.rendererFeatures)
            if (f is KuwaharaEffectRenderFeature) { Debug.Log("[R45A2] feature present"); return; }

        var feature = ScriptableObject.CreateInstance<KuwaharaEffectRenderFeature>();
        feature.name = "KuwaharaEffect";
        AssetDatabase.AddObjectToAsset(feature, data);
        data.rendererFeatures.Add(feature);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
        var so = new SerializedObject(data);
        var map = so.FindProperty("m_RendererFeatureMap");
        map.arraySize = data.rendererFeatures.Count;
        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Debug.Log("[R45A2] feature added");
    }

    [MenuItem("R45/A2 Capture")]
    public static void Run()
    {
        var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
        KuwaharaEffectRenderFeature feature = null;
        if (data != null)
            foreach (var f in data.rendererFeatures)
                if (f is KuwaharaEffectRenderFeature k) { feature = k; break; }
        if (feature == null) { Debug.LogError("[R45A2] feature missing; run R45A2Capture.Setup first"); return; }

        EditorSceneManager.OpenScene(ScenePath);
        var old = GameObject.Find("[R45A2]");
        if (old != null) Object.DestroyImmediate(old);

        var root = new GameObject("[R45A2]");
        InstantiateFbx(Content + "/Island/island_b2.fbx", root.transform);
        var names = new[] { "bungalow", "hut", "shop", "tower" };
        for (int i = 0; i < names.Length; i++)
        {
            var b = InstantiateFbx(Content + "/Buildings/" + names[i] + ".fbx", root.transform);
            b.transform.position = new Vector3(-6f + i * 4f, 7f, -6f);
        }

        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "A2Lit" };
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Content + "/Generated/A0aBase.asset");
        if (tex != null) mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", tex != null ? Color.white : new Color(0.62f, 0.58f, 0.52f));
        mat.SetFloat("_Smoothness", 0.1f);
        Assign(root, mat);

        var sun = Object.FindObjectOfType<Light>();
        if (sun != null)
        {
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
            sun.shadows = LightShadows.Soft;
        }
        var probe = new SphericalHarmonicsL2();
        probe.AddAmbientLight(new Color(0.14f, 0.16f, 0.21f));
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.14f, 0.16f, 0.21f);
        RenderSettings.ambientProbe = probe;

        var cam = Camera.main;
        if (cam == null) cam = Object.FindObjectOfType<Camera>();
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.orthographic = true;
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../ArtSource/R45Evidence/A2"));
        Directory.CreateDirectory(outDir);

        var bb = new Bounds(new Vector3(-6f, 7f, 0f), Vector3.one * 3f);
        var bungalow = root.transform.Find("bungalow");
        bool hasBb = false;
        if (bungalow != null)
        {
            foreach (var r in bungalow.GetComponentsInChildren<Renderer>())
            {
                if (!hasBb) { bb = r.bounds; hasBb = true; }
                else bb.Encapsulate(r.bounds);
            }
        }
        float bsize = Mathf.Max(bb.extents.x, Mathf.Max(bb.extents.y, bb.extents.z)) * 1.5f;
        var island = new View("island", new Vector3(0f, 0f, -50f), 12.5f);
        var bung = new View("bungalow", new Vector3(bb.center.x, bb.center.y, -50f), bsize);

        feature.EffectEnabled = false;
        Shoot(cam, rt, outDir, island, "a2_before_island");
        Shoot(cam, rt, outDir, bung, "a2_before_bungalow");

        feature.EffectEnabled = true;
        feature.EffectType = KuwaharaEffectType.Basic;
        feature.Passes = 1;
        foreach (int k in new[] { 3, 5, 8 })
        {
            feature.KernelSize = k;
            Shoot(cam, rt, outDir, island, "a2_k" + k + "_island");
            if (k == 5) Shoot(cam, rt, outDir, bung, "a2_k5_bungalow");
        }
        feature.KernelSize = 5;
        feature.Passes = 2;
        Shoot(cam, rt, outDir, bung, "a2_k5_p2_bungalow");

        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Debug.Log("[R45A2] wrote " + outDir);
    }

    static void Shoot(Camera cam, RenderTexture rt, string dir, View v, string name)
    {
        cam.transform.position = v.pos;
        cam.orthographicSize = v.size;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = prev;
    }

    static void Assign(GameObject root, Material m)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = m;
            r.sharedMaterials = mats;
        }
    }

    static GameObject InstantiateFbx(string path, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogError("[R45A2] missing " + path); return null; }
        var go = Object.Instantiate(prefab, parent);
        go.name = Path.GetFileNameWithoutExtension(path);
        return go;
    }

    class View
    {
        public string name; public Vector3 pos; public float size;
        public View(string n, Vector3 p, float s) { name = n; pos = p; size = s; }
    }
}
