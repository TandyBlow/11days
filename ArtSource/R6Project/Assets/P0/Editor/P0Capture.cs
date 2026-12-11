// P0 migrated-scene capture: same cameras and conditions as the original Boat Attack baseline.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class P0Capture
{
    const string ScenePath = "Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity";

    static string OutDir()
    {
        string dir = Environment.GetEnvironmentVariable("P0_OUT");
        if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("P0Captures/migrated");
        Directory.CreateDirectory(dir);
        return dir;
    }

    static void FreezeDay()
    {
        var dnc = UnityEngine.Object.FindObjectOfType<BoatAttack.DayNightController>();
        if (dnc != null)
        {
            dnc.autoIcrement = false;
            dnc.SetTimeOfDay(0.45f, true);
        }
    }

    static string Render(Camera cam, string safe)
    {
        string path = Path.Combine(OutDir(), safe + ".png");
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        return path;
    }

    public static void CaptureAll()
    {
        EditorSceneManager.OpenScene(ScenePath);
        FreezeDay();
        var entries = new List<string>();

        var main = Camera.main;
        if (main != null)
        {
            string path = Render(main, "Main_Camera");
            entries.Add(ShotJson("Main_Camera", "scene camera", main, path));
        }
        string[] wanted = { "Shot1", "Shot2", "Shot3", "Shot4", "FishermansBay", "ShaggyCove", "BlimpCamera", "Cutscene_TopDown", "DroneCam", "CM vcam1" };
        foreach (var name in wanted)
        {
            foreach (var v in UnityEngine.Object.FindObjectsOfType<CinemachineVirtualCamera>(true))
            {
                if (v.name != name) continue;
                try
                {
                    v.InternalUpdateCameraState(Vector3.up, 0.1f);
                    var st = v.State;
                    var go = new GameObject("P0CaptureCam");
                    var cam = go.AddComponent<Camera>();
                    go.transform.position = st.FinalPosition;
                    go.transform.rotation = st.FinalOrientation;
                    cam.orthographic = st.Lens.Orthographic;
                    cam.orthographicSize = st.Lens.OrthographicSize;
                    cam.fieldOfView = st.Lens.FieldOfView;
                    cam.nearClipPlane = st.Lens.NearClipPlane;
                    cam.farClipPlane = st.Lens.FarClipPlane;
                    cam.clearFlags = CameraClearFlags.Skybox;
                    string safe = name.Replace(' ', '_');
                    string path = Render(cam, safe);
                    entries.Add(ShotJson(safe, "cinemachine " + name, cam, path));
                    UnityEngine.Object.DestroyImmediate(go);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[P0Capture] vcam " + name + " failed: " + e.Message);
                }
            }
        }
        entries.Add(CaptureIso("GameView_Iso", new Vector3(79f, 0f, 75f), 60f));
        entries.Add(CaptureIso("GameView_Iso_Pier", new Vector3(88f, 0f, -71f), 60f));

        var sun = RenderSettings.sun;
        var pipeline = GraphicsSettings.defaultRenderPipeline;
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"scene\": \"" + ScenePath + "\",");
        sb.AppendLine("  \"lighting\": \"scene serialized sun (DayNightController absent)\",");
        sb.AppendLine("  \"resolution\": \"1920x1080\",");
        sb.AppendLine("  \"colorSpace\": \"" + PlayerSettings.colorSpace + "\",");
        sb.AppendLine("  \"pipeline\": \"" + (pipeline != null ? pipeline.name : "null") + "\",");
        sb.AppendLine("  \"activePipeline\": \"" + (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "null") + "\",");
        sb.AppendLine("  \"quality\": \"" + QualitySettings.names[QualitySettings.GetQualityLevel()] + "\",");
        sb.AppendLine("  \"sun\": {\"rot\":\"" + (sun != null ? sun.transform.eulerAngles.ToString("F2") : "none") +
                      "\",\"intensity\":\"" + (sun != null ? sun.intensity.ToString("F3", CultureInfo.InvariantCulture) : "none") + "\"},");
        sb.AppendLine("  \"fog\": \"" + RenderSettings.fogColor + "\",");
        sb.AppendLine("  \"ambient\": \"" + RenderSettings.ambientSkyColor + "\",");
        sb.AppendLine("  \"shots\": [");
        sb.AppendLine(string.Join(",\n", entries));
        sb.AppendLine("  ]");
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(OutDir(), "shots.json"), sb.ToString());
        Debug.Log("[P0Capture] done " + entries.Count);
    }

    public static void ReportPipeline()
    {
        var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        Debug.Log("[P0Capture] pipeline=" + (pipeline != null ? pipeline.name : "null") +
                  " colorSpace=" + PlayerSettings.colorSpace +
                  " quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()]);
        var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(
            "Assets/ThirdParty/BoatAttack/Data/UniversalRP/BoatDemoRenderer.asset");
        if (data != null)
        {
            var prop = typeof(ScriptableRendererData).GetProperty("rendererFeatures", BindingFlags.Public | BindingFlags.Instance);
            var features = prop != null ? prop.GetValue(data) as System.Collections.IList : null;
            if (features != null)
                foreach (var f in features)
                {
                    var feature = f as ScriptableRendererFeature;
                    Debug.Log("[P0Capture] feature=" + (feature != null
                        ? feature.GetType().Name + ":" + feature.name + " active=" + feature.isActive
                        : "null"));
                }
        }
    }

    static string CaptureIso(string name, Vector3 center, float size)
    {
        var rot = Quaternion.Euler(26.565f, 45f, 0f);
        var fwd = rot * Vector3.forward;
        var go = new GameObject("P0IsoCam");
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.transform.rotation = rot;
        cam.transform.position = center - fwd * 120f;
        cam.orthographicSize = size;
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 3000f;
        cam.clearFlags = CameraClearFlags.Skybox;
        string path = Render(cam, name);
        string json = ShotJson(name, "orthographic iso 26.565/45", cam, path);
        UnityEngine.Object.DestroyImmediate(go);
        return json;
    }

    static string ShotJson(string safe, string type, Camera cam, string path)
    {
        var v = cam.transform.position;
        var e = cam.transform.eulerAngles;
        return string.Format(
            "    {{\"name\":\"{0}\",\"type\":\"{1}\",\"file\":\"{2}\",\"pos\":[{3:F3},{4:F3},{5:F3}],\"rot\":[{6:F2},{7:F2},{8:F2}],\"ortho\":{9},\"size\":{10:F3},\"fov\":{11}}}",
            safe, type, Path.GetFileName(path), v.x, v.y, v.z, e.x, e.y, e.z,
            cam.orthographic ? "true" : "false", cam.orthographicSize,
            cam.fieldOfView.ToString("F2", CultureInfo.InvariantCulture));
    }
}
