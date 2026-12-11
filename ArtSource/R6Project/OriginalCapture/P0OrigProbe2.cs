// Original-project probe: light probes and bay props at the same camera.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class P0OrigProbe2 : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-p0origprobe2") < 0) return;
        var go = new GameObject("[P0OrigProbe2]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<P0OrigProbe2>();
    }

    const int W = 1280, H = 720;
    static readonly int[] SX = { 792, 852, 912, 933, 965, 1000 };
    static readonly int[] SY = { 429, 424, 412, 388, 375, 360 };
    static readonly string[] SN = { "ramp1", "ramp2", "ramp3", "buoyA", "buoyB", "water" };

    Camera cam;
    RenderTexture rt;
    Texture2D tex;
    string dir;

    IEnumerator Start()
    {
        dir = Environment.GetEnvironmentVariable("P0_OUT_ORIG");
        if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("P0Captures/origprobe2");
        Directory.CreateDirectory(dir);
        yield return new WaitForSeconds(8f);

        var go = new GameObject("P0OrigCam");
        cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 500f;
        cam.fieldOfView = 77f;
        cam.transform.position = new Vector3(89.3f, 3.6f, -66.4f);
        cam.transform.rotation = Quaternion.Euler(11.1f, 34.52f, 0f);
        rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        cam.targetTexture = rt;

        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"samples\":[" + SamplesJson() + "],");
        sb.AppendLine("  \"lighting\": " + LightingJson() + ",");
        sb.AppendLine("  \"baseline\":{" + SampleJson() + "},");
        Save("orig2_default.png");

        var targets = new List<Renderer>();
        foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>())
        {
            string p = PathOf(r.transform);
            if (p.Contains("Props_Floating/Arrows/Arrow (1") || p.Contains("Props_Floating/Buoys/Buoy (46)") ||
                p.Contains("Props_Floating/Buoys/Buoy (47)") || p.Contains("FisherBay/JettyLong01 (12)"))
                targets.Add(r);
        }
        sb.AppendLine("  \"targets\":[" + string.Join(",", targets.ConvertAll(r => "\"" + Esc(PathOf(r.transform)) + "\"").ToArray()) + "],");
        sb.AppendLine("  \"targetInfo\":[" + string.Join(",\n", targets.ConvertAll(r => TargetJson(r)).ToArray()) + "],");

        var sun = RenderSettings.sun;
        var aMode = RenderSettings.ambientMode;
        var aLight = RenderSettings.ambientLight;
        var aInt = RenderSettings.ambientIntensity;
        var lpu = new List<LightProbeUsage>();
        foreach (var r in targets) lpu.Add(r.lightProbeUsage);
        var origMats = new List<Material[]>();
        foreach (var r in targets) origMats.Add(r.sharedMaterials);

        var tests = new List<string>();
        tests.Add(Run("flatambient", () => { RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.white; RenderSettings.ambientIntensity = 1f; DynamicGI.UpdateEnvironment(); },
                      () => { RenderSettings.ambientMode = aMode; RenderSettings.ambientLight = aLight; RenderSettings.ambientIntensity = aInt; DynamicGI.UpdateEnvironment(); }));
        tests.Add(Run("blackambient", () => { RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black; RenderSettings.ambientIntensity = 0f; DynamicGI.UpdateEnvironment(); },
                      () => { RenderSettings.ambientMode = aMode; RenderSettings.ambientLight = aLight; RenderSettings.ambientIntensity = aInt; DynamicGI.UpdateEnvironment(); }));
        tests.Add(Run("probeoff_sky", () => { foreach (var r in targets) r.lightProbeUsage = LightProbeUsage.Off; },
                      () => { for (int i = 0; i < targets.Count; i++) targets[i].lightProbeUsage = lpu[i]; }));
        tests.Add(Run("unlitwhite", () => { SetMats(targets, Shader.Find("Universal Render Pipeline/Unlit"), Color.white); },
                      () => { RestoreMats(targets, origMats); }));
        sb.AppendLine("  \"tests\":[" + string.Join(",\n", tests.ToArray()) + "]");
        sb.AppendLine("}");

        File.WriteAllText(Path.Combine(dir, "orig2.json"), sb.ToString());
        Debug.Log("[P0OrigProbe2] done targets=" + targets.Count);
#if UNITY_EDITOR
        EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }

    string Run(string name, Action apply, Action restore)
    {
        Color before = Sample(0);
        apply();
        Color after = Sample(0);
        Save("orig2_" + name + ".png");
        string all = SampleJson();
        string info = "{\"name\":\"" + name + "\",\"pt0\":\"" + SN[0] + "\",\"before\":\"" + Col(before) + "\",\"after\":\"" + Col(after) + "\",\"all\":{" + all + "}}";
        restore();
        Sample(0);
        return info;
    }

    void SetMats(List<Renderer> targets, Shader sh, Color c)
    {
        var m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        foreach (var r in targets)
        {
            var arr = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = m;
            r.sharedMaterials = arr;
        }
    }

    static void RestoreMats(List<Renderer> targets, List<Material[]> orig)
    {
        for (int i = 0; i < targets.Count; i++) targets[i].sharedMaterials = orig[i];
    }

    string LightingJson()
    {
        var sun = RenderSettings.sun;
        var sh = RenderSettings.ambientProbe;
        var dirs = new[] { Vector3.up, Vector3.forward, Vector3.right };
        var cols = new Color[3];
        sh.Evaluate(dirs, cols);
        var lms = LightmapSettings.lightmaps;
        var names = new List<string>();
        foreach (var lm in lms) if (lm.lightmapColor != null) names.Add(lm.lightmapColor.name);
        var sb = new StringBuilder();
        sb.Append("{");
        sb.Append("\"sun\":\"" + (sun != null ? Esc(sun.name) : "null") + "\",");
        sb.Append("\"sunBake\":\"" + (sun != null ? sun.lightmapBakeType.ToString() : "") + "\",");
        sb.Append("\"sunShadows\":\"" + (sun != null ? sun.shadows.ToString() : "") + "\",");
        sb.Append("\"sunRot\":\"" + F3(sun.transform.eulerAngles) + "\",");
        sb.Append("\"ambientMode\":\"" + RenderSettings.ambientMode + "\",");
        sb.Append("\"ambientLight\":\"" + F4(RenderSettings.ambientLight) + "\",");
        sb.Append("\"ambientIntensity\":" + F(RenderSettings.ambientIntensity) + ",");
        sb.Append("\"shUp\":\"" + Col(cols[0]) + "\",\"shFwd\":\"" + Col(cols[1]) + "\",\"shRight\":\"" + Col(cols[2]) + "\",");
        sb.Append("\"lightmaps\":" + lms.Length + ",\"lightmapNames\":\"" + Esc(string.Join("|", names.ToArray())) + "\",");
        sb.Append("\"lightProbes\":" + (LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : -1) + ",");
        sb.Append("\"defaultReflectionMode\":\"" + RenderSettings.defaultReflectionMode + "\",");
        sb.Append("\"customReflection\":\"" + (RenderSettings.customReflection != null ? Esc(RenderSettings.customReflection.name) : "null") + "\",");
        sb.Append("\"skybox\":\"" + (RenderSettings.skybox != null ? Esc(RenderSettings.skybox.name) : "null") + "\"");
        sb.Append("}");
        return sb.ToString();
    }

    string TargetJson(Renderer r)
    {
        var sb = new StringBuilder();
        sb.Append("{\"path\":\"" + Esc(PathOf(r.transform)) + "\"");
        sb.Append(",\"enabled\":" + (r.enabled ? "true" : "false"));
        sb.Append(",\"receiveShadows\":" + (r.receiveShadows ? "true" : "false"));
        sb.Append(",\"cast\":\"" + r.shadowCastingMode + "\"");
        sb.Append(",\"lightProbe\":\"" + r.lightProbeUsage + "\"");
        sb.Append(",\"reflectionProbe\":\"" + r.reflectionProbeUsage + "\"");
        sb.Append(",\"lightmapIndex\":" + r.lightmapIndex);
        sb.Append(",\"lightmapScaleOffset\":\"" + F4(r.lightmapScaleOffset) + "\"");
#if UNITY_EDITOR
        StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
        sb.Append(",\"staticFlags\":\"" + flags + "\"");
#endif
        try
        {
            SphericalHarmonicsL2 sh;
            LightProbes.GetInterpolatedProbe(r.bounds.center, r, out sh);
            var dirs = new[] { Vector3.up, r.transform.forward, r.transform.right };
            var cols = new Color[3];
            sh.Evaluate(dirs, cols);
            sb.Append(",\"probeUp\":\"" + Col(cols[0]) + "\",\"probeFwd\":\"" + Col(cols[1]) + "\",\"probeRight\":\"" + Col(cols[2]) + "\"");
        }
        catch { }
        var m = r.sharedMaterial;
        sb.Append(",\"mat\":\"" + (m != null ? Esc(m.name) : "") + "\",\"shader\":\"" + (m != null && m.shader != null ? Esc(m.shader.name) : "") + "\"");
        sb.Append(",\"keywords\":\"" + (m != null ? Esc(string.Join(" ", m.shaderKeywords)) : "") + "\"");
        sb.Append("}");
        return sb.ToString();
    }

    Color Sample(int i)
    {
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        return tex.GetPixel(SX[i], SY[i]);
    }

    void Save(string name)
    {
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG());
    }

    string SampleJson()
    {
        var parts = new List<string>();
        for (int i = 0; i < SX.Length; i++)
            parts.Add("\"" + SN[i] + "\":\"" + Col(Sample(i)) + "\"");
        return string.Join(",", parts.ToArray());
    }

    static string SamplesJson()
    {
        var parts = new List<string>();
        for (int i = 0; i < SX.Length; i++)
            parts.Add("{\"name\":\"" + SN[i] + "\",\"x\":" + SX[i] + ",\"y\":" + SY[i] + "}");
        return string.Join(",", parts.ToArray());
    }

    static string Col(Color c)
    {
        return ((int)(c.r * 255f)) + "/" + ((int)(c.g * 255f)) + "/" + ((int)(c.b * 255f));
    }

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        while (t != null) { parts.Add(t.name); t = t.parent; }
        parts.Reverse();
        return string.Join("/", parts.ToArray());
    }

    static string Esc(string s) { return string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "/").Replace("\"", "'"); }
    static string F(float v) { return v.ToString("F2", CultureInfo.InvariantCulture); }
    static string F3(Vector3 v) { return v.x.ToString("F2", CultureInfo.InvariantCulture) + "," + v.y.ToString("F2", CultureInfo.InvariantCulture) + "," + v.z.ToString("F2", CultureInfo.InvariantCulture); }
    static string F4(Vector4 v) { return v.x.ToString("F2", CultureInfo.InvariantCulture) + "," + v.y.ToString("F2", CultureInfo.InvariantCulture) + "," + v.z.ToString("F2", CultureInfo.InvariantCulture) + "," + v.w.ToString("F2", CultureInfo.InvariantCulture); }
    static string F4(Color c) { return c.r.ToString("F2", CultureInfo.InvariantCulture) + "," + c.g.ToString("F2", CultureInfo.InvariantCulture) + "," + c.b.ToString("F2", CultureInfo.InvariantCulture) + "," + c.a.ToString("F2", CultureInfo.InvariantCulture); }
}
