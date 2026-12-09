// R45 A0b: compare Cyanilux-style custom lighting against URP Lit on the same meshes.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class R45A0bCapture
{
    const string Content = "Assets/R45/Content";
    const string ScenePath = "Assets/R45/Scenes/R45Lab.unity";

    [MenuItem("R45/A0b Capture")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var old = GameObject.Find("[R45A0b]");
        if (old != null) Object.DestroyImmediate(old);

        var root = new GameObject("[R45A0b]");
        InstantiateFbx(Content + "/Island/island_b2.fbx", root.transform);
        var buildings = new GameObject[4];
        var names = new[] { "bungalow", "hut", "shop", "tower" };
        for (int i = 0; i < names.Length; i++)
        {
            buildings[i] = InstantiateFbx(Content + "/Buildings/" + names[i] + ".fbx", root.transform);
            buildings[i].transform.position = new Vector3(-6f + i * 4f, 7f, -6f);
        }

        var lit = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "A0bLit" };
        lit.SetColor("_BaseColor", new Color(0.62f, 0.58f, 0.52f));
        lit.SetFloat("_Smoothness", 0.1f);
        lit.SetFloat("_Metallic", 0f);

        var custom = new Material(Shader.Find("R45/CyaniluxLit")) { name = "A0bCustom" };
        if (custom.shader == null) { Debug.LogError("[R45A0b] custom shader missing"); return; }
        custom.SetColor("_BaseColor", new Color(0.62f, 0.58f, 0.52f));
        custom.SetColor("_RimColor", new Color(0.90f, 0.80f, 0.60f));
        custom.SetFloat("_RimPower", 3f);
        custom.SetFloat("_BandLow", 0.15f);
        custom.SetFloat("_BandHigh", 0.45f);
        custom.SetFloat("_ShadowFloor", 0.25f);
        custom.SetFloat("_AmbientBoost", 1f);

        var sun = Object.FindObjectOfType<Light>();
        if (sun != null)
        {
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
            sun.shadows = LightShadows.Soft;
        }

        // Constant ambient probe so both materials see the same SampleSH value.
        var probe = new SphericalHarmonicsL2();
        probe.AddAmbientLight(new Color(0.14f, 0.16f, 0.21f));
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.14f, 0.16f, 0.21f);
        RenderSettings.ambientProbe = probe;

        var cam = Camera.main;
        if (cam == null) cam = Object.FindObjectOfType<Camera>();
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.orthographic = true;
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../ArtSource/R45Evidence/A0b"));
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
        Debug.Log("[R45A0b] bungalow center=" + bb.center + " size=" + bsize);

        var views = new[]
        {
            new View("island", new Vector3(0f, 0f, -50f), 12.5f),
            new View("bungalow", new Vector3(bb.center.x, bb.center.y, -50f), bsize),
        };

        Assign(root, lit);
        foreach (var v in views) Shoot(cam, rt, outDir, v, "a0b_lit_" + v.name + "_dbg0", 0);

        Assign(root, custom);
        foreach (var v in views) Shoot(cam, rt, outDir, v, "a0b_custom_" + v.name + "_dbg0", 0);
        foreach (int d in new[] { 1, 2, 3, 4 }) Shoot(cam, rt, outDir, views[1], "a0b_custom_bungalow_dbg" + d, d);

        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Debug.Log("[R45A0b] wrote " + outDir);
    }

    static void Shoot(Camera cam, RenderTexture rt, string dir, View v, string name, int dbg)
    {
        cam.transform.position = v.pos;
        cam.orthographicSize = v.size;
        Shader.SetGlobalFloat("_R45DebugView", dbg);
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
        if (prefab == null) { Debug.LogError("[R45A0b] missing " + path); return null; }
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
