// Bay prop probe: identify arrow/buoy and test lighting state.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class P0RampProbe2 : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-p0ramp2") < 0) return;
        var go = new GameObject("[P0RampProbe2]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<P0RampProbe2>();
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
        dir = Environment.GetEnvironmentVariable("P0_OUT");
        if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("P0Captures/ramp2");
        Directory.CreateDirectory(dir);
        yield return new WaitForSeconds(8f);

        var go = new GameObject("P0RampCam");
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
        Save("ramp2_default.png");

        var targets = Identify();
        sb.AppendLine("  \"targets\":[" + string.Join(",", targets.ConvertAll(r => "\"" + Esc(PathOf(r.transform)) + "\"").ToArray()) + "],");
        sb.AppendLine("  \"hits\":[" + string.Join(",\n", HitsJson()) + "],");
        sb.AppendLine("  \"targetInfo\":[" + string.Join(",\n", targets.ConvertAll(r => TargetJson(r)).ToArray()) + "],");

        var mats = new List<Material>();
        foreach (var r in targets)
            foreach (var m in r.sharedMaterials)
                if (m != null && !mats.Contains(m)) mats.Add(m);

        var sun = RenderSettings.sun;
        var sunPos = sun.transform.eulerAngles;
        var sunShadows = sun.shadows;
        var sunIntensity = sun.intensity;
        var aMode = RenderSettings.ambientMode;
        var aLight = RenderSettings.ambientLight;
        var aInt = RenderSettings.ambientIntensity;
        var recv = new List<bool>();
        var lpu = new List<LightProbeUsage>();
        foreach (var r in targets) { recv.Add(r.receiveShadows); lpu.Add(r.lightProbeUsage); }
        var origMats = new List<Material[]>();
        foreach (var r in targets) origMats.Add(r.sharedMaterials);

        var tests = new List<string>();
        tests.Add(Run("target_norecv", () => { foreach (var r in targets) r.receiveShadows = false; },
                      () => { for (int i = 0; i < targets.Count; i++) targets[i].receiveShadows = recv[i]; }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        tests.Add(Run("sun_shadowsoff", () => { sun.shadows = LightShadows.None; },
                      () => { sun.shadows = sunShadows; }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        tests.Add(Run("sun_steep60", () => { sun.transform.rotation = Quaternion.Euler(60f, 240f, 0f); },
                      () => { sun.transform.rotation = Quaternion.Euler(sunPos); }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        tests.Add(Run("sun_az60", () => { sun.transform.rotation = Quaternion.Euler(35f, 60f, 0f); },
                      () => { sun.transform.rotation = Quaternion.Euler(sunPos); }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        tests.Add(Run("unlitwhite", () => { SetMats(targets, Shader.Find("Universal Render Pipeline/Unlit"), Color.white); },
                      () => { RestoreMats(targets, origMats); }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        tests.Add(Run("litwhite", () => { SetMats(targets, Shader.Find("Universal Render Pipeline/Lit"), Color.white); },
                      () => { RestoreMats(targets, origMats); }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        tests.Add(Run("flatambient", () => { RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.white; RenderSettings.ambientIntensity = 1f; DynamicGI.UpdateEnvironment(); },
                      () => { RenderSettings.ambientMode = aMode; RenderSettings.ambientLight = aLight; RenderSettings.ambientIntensity = aInt; DynamicGI.UpdateEnvironment(); }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        tests.Add(Run("blackambient", () => { RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black; RenderSettings.ambientIntensity = 0f; DynamicGI.UpdateEnvironment(); },
                      () => { RenderSettings.ambientMode = aMode; RenderSettings.ambientLight = aLight; RenderSettings.ambientIntensity = aInt; DynamicGI.UpdateEnvironment(); }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        tests.Add(Run("probeoff_sky", () => { foreach (var r in targets) r.lightProbeUsage = LightProbeUsage.Off; },
                      () => { for (int i = 0; i < targets.Count; i++) targets[i].lightProbeUsage = lpu[i]; }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        tests.Add(Run("probeoff_flat", () => { foreach (var r in targets) r.lightProbeUsage = LightProbeUsage.Off; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.white; RenderSettings.ambientIntensity = 1f; DynamicGI.UpdateEnvironment(); },
                      () => { for (int i = 0; i < targets.Count; i++) targets[i].lightProbeUsage = lpu[i]; RenderSettings.ambientMode = aMode; RenderSettings.ambientLight = aLight; RenderSettings.ambientIntensity = aInt; DynamicGI.UpdateEnvironment(); }, sun, sunPos, sunShadows, sunIntensity, aMode, aLight, aInt, targets, origMats, mats));
        sb.AppendLine("  \"tests\":[" + string.Join(",\n", tests.ToArray()) + "]");
        sb.AppendLine("}");

        File.WriteAllText(Path.Combine(dir, "ramp2.json"), sb.ToString());
        Debug.Log("[P0RampProbe2] done targets=" + targets.Count + " mats=" + mats.Count);
#if UNITY_EDITOR
        EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }

    List<Renderer> Identify()
    {
        var all = UnityEngine.Object.FindObjectsOfType<Renderer>();
        var cands = new List<Renderer>[SX.Length];
        for (int i = 0; i < SX.Length; i++)
        {
            cands[i] = new List<Renderer>();
            var sp = new Vector3(SX[i], SY[i], 0f);
            foreach (var r in all)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                Vector3 c = cam.WorldToScreenPoint(r.bounds.center);
                if (c.z <= 0f || c.z > 300f) continue;
                if (Mathf.Abs(c.x - sp.x) > 120f || Mathf.Abs(c.y - sp.y) > 120f) continue;
                if (r.bounds.extents.magnitude > 60f) continue;
                cands[i].Add(r);
            }
            var ray = cam.ScreenPointToRay(new Vector3(SX[i], SY[i], 0f));
            foreach (var h in Physics.RaycastAll(ray, 500f))
            {
                var r = h.collider.GetComponent<Renderer>();
                if (r == null) r = h.collider.GetComponentInChildren<Renderer>();
                if (r != null && !cands[i].Contains(r)) cands[i].Add(r);
            }
            cands[i].Sort((a, b) => Vector3.Distance(cam.transform.position, a.bounds.center).CompareTo(Vector3.Distance(cam.transform.position, b.bounds.center)));
        }

        var found = new List<Renderer>();
        for (int i = 0; i < SX.Length; i++)
        {
            Color baseC = Sample(i);
            int tries = 0;
            foreach (var r in cands[i])
            {
                if (tries++ >= 16) break;
                r.enabled = false;
                Color offC = Sample(i);
                r.enabled = true;
                if (Delta(baseC, offC) > 2 && !found.Contains(r)) found.Add(r);
            }
            Sample(i);
        }
        return found;
    }

    string Run(string name, Action apply, Action restore, Light sun, Vector3 sunPos, LightShadows sunShadows, float sunIntensity,
               AmbientMode aMode, Color aLight, float aInt, List<Renderer> targets, List<Material[]> origMats, List<Material> mats)
    {
        Color before = Sample(0);
        apply();
        Color after = Sample(0);
        Save("ramp2_" + name + ".png");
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
        sb.Append("\"sunStrength\":" + F(sun != null ? sun.shadowStrength : 0f) + ",");
        sb.Append("\"sunRot\":\"" + F3(sun.transform.eulerAngles) + "\",");
        sb.Append("\"ambientMode\":\"" + RenderSettings.ambientMode + "\",");
        sb.Append("\"ambientLight\":\"" + F4(RenderSettings.ambientLight) + "\",");
        sb.Append("\"ambientIntensity\":" + F(RenderSettings.ambientIntensity) + ",");
        sb.Append("\"shUp\":\"" + Col(cols[0]) + "\",\"shFwd\":\"" + Col(cols[1]) + "\",\"shRight\":\"" + Col(cols[2]) + "\",");
        sb.Append("\"lightmaps\":" + lms.Length + ",\"lightmapNames\":\"" + Esc(string.Join("|", names.ToArray())) + "\",");
        sb.Append("\"lightProbes\":" + (LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : -1) + ",");
        var lb = LightmapSettings.lightProbes;
        int bakedLen = lb != null ? lb.bakedProbes.Length : -1;
        sb.Append("\"bakedProbes\":" + bakedLen + ",");
        if (lb != null && bakedLen > 0)
        {
            var d0 = new[] { Vector3.up };
            var c0 = new Color[1];
            lb.bakedProbes[0].Evaluate(d0, c0);
            sb.Append("\"baked0Up\":\"" + Col(c0[0]) + "\",");
        }
        sb.Append("\"defaultReflectionMode\":\"" + RenderSettings.defaultReflectionMode + "\",");
        sb.Append("\"customReflection\":\"" + (RenderSettings.customReflectionTexture != null ? Esc(RenderSettings.customReflectionTexture.name) : "null") + "\",");
        sb.Append("\"skybox\":\"" + (RenderSettings.skybox != null ? Esc(RenderSettings.skybox.name) : "null") + "\"");
        sb.Append("}");
        return sb.ToString();
    }

    string TargetJson(Renderer r)
    {
        var sb = new StringBuilder();
        sb.Append("{\"path\":\"" + Esc(PathOf(r.transform)) + "\"");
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
            bool ok = true;
            var dirs = new[] { Vector3.up, r.transform.forward, r.transform.right };
            var cols = new Color[3];
            sh.Evaluate(dirs, cols);
            sb.Append(",\"probeOk\":" + (ok ? "true" : "false"));
            sb.Append(",\"probeUp\":\"" + Col(cols[0]) + "\",\"probeFwd\":\"" + Col(cols[1]) + "\",\"probeRight\":\"" + Col(cols[2]) + "\"");
        }
        catch { }
        sb.Append("}");
        return sb.ToString();
    }

    List<string> HitsJson()
    {
        var list = new List<string>();
        var sun = RenderSettings.sun;
        for (int i = 0; i < SX.Length; i++)
        {
            var ray = cam.ScreenPointToRay(new Vector3(SX[i], SY[i], 0f));
            var hs = Physics.RaycastAll(ray, 500f);
            Array.Sort(hs, (a, b) => a.distance.CompareTo(b.distance));
            if (hs.Length == 0)
            {
                list.Add("{\"pt\":\"" + SN[i] + "\",\"hit\":\"none\"}");
                continue;
            }
            var h = hs[0];
            var r = h.collider.GetComponent<Renderer>();
            if (r == null) r = h.collider.GetComponentInChildren<Renderer>();
            float ndotl = sun != null ? Vector3.Dot(h.normal, -sun.transform.forward) : 0f;
            string probe = "";
            if (r != null)
            {
                try
                {
                    SphericalHarmonicsL2 sh;
                    LightProbes.GetInterpolatedProbe(r.bounds.center, r, out sh);
                    var dirs = new[] { h.normal };
                    var cols = new Color[1];
                    sh.Evaluate(dirs, cols);
                    probe = ",\"probeAtColor\":\"" + Col(cols[0]) + "\"";
                }
                catch { }
            }
            list.Add("{\"pt\":\"" + SN[i] + "\",\"collider\":\"" + Esc(PathOf(h.collider.transform)) + "\",\"renderer\":\"" +
                     (r != null ? Esc(PathOf(r.transform)) : "") + "\",\"dist\":" + F(h.distance) +
                     ",\"normal\":\"" + F3(h.normal) + "\",\"ndotl\":" + F(ndotl) + probe + "}");
        }
        return list;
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

    static float Delta(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) * 255f + Mathf.Abs(a.g - b.g) * 255f + Mathf.Abs(a.b - b.b) * 255f;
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
