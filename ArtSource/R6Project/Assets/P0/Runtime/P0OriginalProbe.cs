// Original-project probe: capture the running race at the bay for the boat-shader comparison.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class P0OriginalProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-p0origprobe") < 0) return;
        var go = new GameObject("[P0OriginalProbe]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<P0OriginalProbe>();
    }

    IEnumerator Start()
    {
        string dir = Environment.GetEnvironmentVariable("P0_OUT");
        if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("P0Captures/original_runtime");
        Directory.CreateDirectory(dir);
        yield return new WaitForSeconds(5f);

        var sun = RenderSettings.sun;
        var diag = new StringBuilder();
        diag.AppendLine("{");
        diag.AppendLine("  \"sun\": \"" + (sun != null ? sun.transform.eulerAngles.ToString("F2", CultureInfo.InvariantCulture) : "none") + "\",");
        diag.AppendLine("  \"quality\": \"" + QualitySettings.names[QualitySettings.GetQualityLevel()] + "\",");
        diag.AppendLine("  \"activePipeline\": \"" + (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "null") + "\",");
        diag.AppendLine("  \"boats\": [");
        var boats = UnityEngine.Object.FindObjectsOfType<BoatAttack.Boat>();
        for (int i = 0; i < boats.Length; i++)
        {
            var b = boats[i];
            var mat = b.boatRenderer != null ? b.boatRenderer.sharedMaterial : null;
            diag.Append("    {\"name\":\"" + b.name + "\",\"mat\":\"" + (mat != null ? mat.name : "null") +
                        "\",\"shader\":\"" + (mat != null && mat.shader != null ? mat.shader.name : "null") +
                        "\",\"queue\":" + (mat != null ? mat.renderQueue : 0) +
                        ",\"c1\":" + Col(mat, "_Color1") +
                        ",\"c2\":" + Col(mat, "_Color2") + "}");
            diag.AppendLine(i == boats.Length - 1 ? "" : ",");
        }
        diag.AppendLine("  ],");
        diag.AppendLine("  \"raceMaterials\": [");
        var seen = new HashSet<Material>();
        var list = new List<Material>();
        foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m == null) continue;
            if (!(m.name.StartsWith("Interceptor") || m.name.StartsWith("Renegade"))) continue;
            if (seen.Add(m)) list.Add(m);
        }
        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            diag.Append("    {\"mat\":\"" + m.name + "\",\"shader\":\"" + (m.shader != null ? m.shader.name : "null") +
                        "\",\"queue\":" + m.renderQueue + ",\"c1\":" + Col(m, "_Color1") + ",\"c2\":" + Col(m, "_Color2") +
                        ",\"tex\":[");
            var texNames = m.GetTexturePropertyNames();
            int c = 0;
            for (int t = 0; t < texNames.Length && c < 8; t++)
            {
                var tex = m.GetTexture(texNames[t]);
                if (tex == null) continue;
                if (c > 0) diag.Append(",");
                diag.Append("\"" + texNames[t] + "=" + tex.name + "\"");
                c++;
            }
            diag.Append("]}");
            diag.AppendLine(i == list.Count - 1 ? "" : ",");
        }
        diag.AppendLine("  ]");
        diag.AppendLine("}");
        File.WriteAllText(Path.Combine(dir, "diag.json"), diag.ToString());

        var go = new GameObject("P0ProbeCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 77f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 500f;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.transform.position = new Vector3(89.3f, 3.6f, -66.4f);
        cam.transform.rotation = Quaternion.Euler(11.1f, 34.52f, 0f);
        for (int i = 0; i < 3; i++)
        {
            Capture(cam, Path.Combine(dir, "original_bay_" + i + ".png"));
            yield return new WaitForSeconds(2f);
        }
        var mainCam = Camera.main;
        if (mainCam != null)
        {
            var brain = mainCam.GetComponent<Cinemachine.CinemachineBrain>();
            var prevPos = mainCam.transform.position;
            var prevRot = mainCam.transform.rotation;
            var prevFov = mainCam.fieldOfView;
            if (brain != null) brain.enabled = false;
            mainCam.transform.SetPositionAndRotation(new Vector3(89.3f, 3.6f, -66.4f), Quaternion.Euler(11.1f, 34.52f, 0f));
            mainCam.fieldOfView = 77f;
            var bayRt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var bayPrev = mainCam.targetTexture;
            mainCam.targetTexture = bayRt;
            yield return null;
            yield return null;
            RenderTexture.active = bayRt;
            var bayTex = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
            bayTex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            bayTex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, "maincam_bay_pose.png"), bayTex.EncodeToPNG());
            UnityEngine.Object.Destroy(bayTex);
            bayRt.Release();
            UnityEngine.Object.Destroy(bayRt);
            mainCam.targetTexture = bayPrev;
            mainCam.transform.SetPositionAndRotation(prevPos, prevRot);
            mainCam.fieldOfView = prevFov;
            if (brain != null) brain.enabled = true;
        }
        if (mainCam != null)
        {
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var prev = mainCam.targetTexture;
            mainCam.targetTexture = rt;
            yield return null;
            yield return null;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, "maincam_chase.png"), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            mainCam.targetTexture = prev;
        }
        yield return PipelineCapture(cam, Path.Combine(dir, "pipeline_bay.png"));
        foreach (var boat in UnityEngine.Object.FindObjectsOfType<BoatAttack.Boat>())
        {
            var mat = boat.boatRenderer != null ? boat.boatRenderer.material : null;
            if (mat == null) continue;
            mat.SetColor("_Color1", Color.white);
            mat.SetColor("_Color2", Color.red);
        }
        yield return new WaitForSeconds(0.5f);
        Capture(cam, Path.Combine(dir, "original_bay_override.png"));
        Debug.Log("[P0OriginalProbe] saved");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }

    IEnumerator PipelineCapture(Camera cam, string path)
    {
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        yield return null;
        yield return null;
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.Destroy(tex);
        cam.targetTexture = null;
        rt.Release();
        UnityEngine.Object.Destroy(rt);
    }

    static void Capture(Camera cam, string path)
    {
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.Destroy(tex);
        rt.Release();
        UnityEngine.Object.Destroy(rt);
    }

    static string Col(Material m, string prop)
    {
        if (m == null || !m.HasProperty(prop)) return "null";
        var c = m.GetColor(prop);
        return "[" + c.r.ToString("F3", CultureInfo.InvariantCulture) + "," +
               c.g.ToString("F3", CultureInfo.InvariantCulture) + "," +
               c.b.ToString("F3", CultureInfo.InvariantCulture) + "," +
               c.a.ToString("F3", CultureInfo.InvariantCulture) + "]";
    }
}
