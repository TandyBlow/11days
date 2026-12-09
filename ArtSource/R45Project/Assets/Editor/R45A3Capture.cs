// R45 A3: stylized water test with depth-based shallow/deep, foam and banded specular.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class R45A3Capture
{
    const string Content = "Assets/R45/Content";
    const string ScenePath = "Assets/R45/Scenes/R45Lab.unity";

    [MenuItem("R45/A3 Capture")]
    public static void Run()
    {
        EnableDepthTexture();
        EditorSceneManager.OpenScene(ScenePath);
        var old = GameObject.Find("[R45A3]");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("[R45A3]");

        var island = InstantiateFbx(Content + "/Island/island_b2.fbx", root.transform);
        var names = new[] { "bungalow", "hut", "shop", "tower" };
        for (int i = 0; i < names.Length; i++)
        {
            var b = InstantiateFbx(Content + "/Buildings/" + names[i] + ".fbx", root.transform);
            b.transform.position = new Vector3(-6f + i * 4f, 7f, -6f);
        }

        var solid = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "A3Solid" };
        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Content + "/Generated/A0aBase.asset");
        if (baseTex != null) { solid.SetTexture("_BaseMap", baseTex); solid.SetColor("_BaseColor", Color.white); }
        else solid.SetColor("_BaseColor", new Color(0.62f, 0.58f, 0.52f));
        solid.SetFloat("_Smoothness", 0.1f);
        Assign(root, solid);

        var sand = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "A3Sand" };
        sand.SetColor("_BaseColor", new Color(0.50f, 0.46f, 0.34f));
        sand.SetFloat("_Smoothness", 0.05f);

        var bed = GameObject.CreatePrimitive(PrimitiveType.Plane);
        bed.name = "A3Seabed";
        bed.transform.position = new Vector3(0f, -9f, 0f);
        bed.transform.localScale = new Vector3(60f, 1f, 60f);
        bed.GetComponent<Renderer>().sharedMaterial = sand;
        Object.DestroyImmediate(bed.GetComponent<Collider>());
        bed.transform.SetParent(root.transform, true);

        var shoal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shoal.name = "A3Shoal";
        shoal.transform.position = new Vector3(0f, -7.6f, 0f);
        shoal.transform.localScale = new Vector3(20f, 1.8f, 14f);
        shoal.GetComponent<Renderer>().sharedMaterial = sand;
        Object.DestroyImmediate(shoal.GetComponent<Collider>());
        shoal.transform.SetParent(root.transform, true);

        var waterMat = new Material(Shader.Find("R45/Water")) { name = "A3Water" };
        if (waterMat.shader == null) { Debug.LogError("[R45A3] water shader missing"); return; }
        waterMat.SetColor("_ShallowColor", new Color(0.34f, 0.62f, 0.66f));
        waterMat.SetColor("_DeepColor", new Color(0.08f, 0.22f, 0.36f));
        waterMat.SetColor("_FoamColor", new Color(0.95f, 0.97f, 0.95f));
        waterMat.SetColor("_SpecColor", new Color(1f, 0.98f, 0.9f));
        waterMat.SetColor("_FresnelColor", new Color(0.75f, 0.9f, 0.95f));
        waterMat.SetFloat("_Alpha", 0.9f);
        waterMat.SetFloat("_DepthRange", 4f);
        waterMat.SetFloat("_FoamDistance", 2.5f);
        waterMat.SetFloat("_WaveAmp", 0.12f);
        waterMat.SetFloat("_WaveScale", 0.45f);
        waterMat.SetFloat("_WaveSpeed", 0.8f);
        waterMat.SetFloat("_SpecPower", 40f);
        waterMat.SetFloat("_FresnelPower", 3f);
        waterMat.SetFloat("_NoiseTiling", 0.15f);
        waterMat.SetFloat("_WaterY", -6f);
        waterMat.SetFloat("_SeabedY", -9f);
        waterMat.SetVector("_ShoalCenter", new Vector4(0f, 0f, 0f, 0f));
        waterMat.SetVector("_ShoalRadius", new Vector4(20f, 14f, 0f, 0f));
        var noise = AssetDatabase.LoadAssetAtPath<Texture2D>(Content + "/Generated/A0aNoise.asset");
        if (noise != null) waterMat.SetTexture("_FoamTex", noise);
        else Debug.LogWarning("[R45A3] A0aNoise missing, foam uses default gray");

        var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
        water.name = "A3Water";
        water.transform.position = new Vector3(0f, -6f, 0f);
        water.transform.localScale = new Vector3(60f, 1f, 60f);
        water.GetComponent<Renderer>().sharedMaterial = waterMat;
        Object.DestroyImmediate(water.GetComponent<Collider>());
        water.transform.SetParent(root.transform, true);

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
        cam.transform.rotation = Quaternion.Euler(3f, 0f, 0f);
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../ArtSource/R45Evidence/A3"));
        Directory.CreateDirectory(outDir);

        var main = new View("main", new Vector3(0f, 0f, -50f), 12.5f);
        var close = new View("close", new Vector3(0f, -3.4f, -50f), 4f);

        waterMat.SetFloat("_Phase", 0f);
        Shoot(cam, rt, outDir, main, waterMat, 0, "a3_water_main");
        Shoot(cam, rt, outDir, close, waterMat, 0, "a3_water_close");
        foreach (int d in new[] { 1, 2, 3, 4, 5, 6 })
            Shoot(cam, rt, outDir, main, waterMat, d, "a3_water_dbg" + d);
        waterMat.SetFloat("_Phase", 1.5f);
        Shoot(cam, rt, outDir, main, waterMat, 0, "a3_water_phase");

        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Debug.Log("[R45A3] wrote " + outDir);
    }

    static void EnableDepthTexture()
    {
        var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) { Debug.LogWarning("[R45A3] URP asset not active"); return; }
        var so = new SerializedObject(urp);
        var p = so.FindProperty("m_RequireDepthTexture");
        if (p != null && !p.boolValue)
        {
            p.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            AssetDatabase.SaveAssets();
            Debug.Log("[R45A3] camera depth texture enabled");
        }
    }

    static void Shoot(Camera cam, RenderTexture rt, string dir, View v, Material mat, int dbg, string name)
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
        Shader.SetGlobalFloat("_R45DebugView", 0);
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
        if (prefab == null) { Debug.LogError("[R45A3] missing " + path); return null; }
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
