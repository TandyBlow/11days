// P0 run video: slow isometric dolly across the migrated scene, 30 fps PNG sequence.
using System;
using System.Collections;
using System.IO;
using Cinemachine;
using UnityEngine;

public class P0VideoProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-p0video") < 0) return;
        var go = new GameObject("[P0VideoProbe]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<P0VideoProbe>();
    }

    IEnumerator Start()
    {
        string dir = Environment.GetEnvironmentVariable("P0_OUT");
        if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("P0Captures/video");
        Directory.CreateDirectory(dir);
        QualitySettings.vSyncCount = 0;

        var dnc = UnityEngine.Object.FindObjectOfType<BoatAttack.DayNightController>();
        if (dnc != null)
        {
            dnc.autoIcrement = false;
            dnc.SetTimeOfDay(0.45f, true);
        }

        var go = new GameObject("P0VideoCam");
        var cam = go.AddComponent<Camera>();
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 3000f;
        cam.clearFlags = CameraClearFlags.Skybox;

        bool persp = Array.IndexOf(Environment.GetCommandLineArgs(), "-p0video-persp") >= 0;
        var rot = Quaternion.Euler(26.565f, 45f, 0f);
        var fwd = rot * Vector3.forward;
        Vector3 basePos = Vector3.zero;
        Quaternion baseRot = rot;
        if (persp)
        {
            basePos = new Vector3(89.3f, 3.6f, -66.4f);
            baseRot = Quaternion.Euler(11.1f, 34.52f, 0f);
            cam.orthographic = false;
            cam.fieldOfView = 77f;
        }
        else
        {
            cam.orthographic = true;
            cam.orthographicSize = 60f;
        }
        var a = new Vector3(79f, 0f, 75f);
        var b = new Vector3(88f, 0f, -71f);
        float duration = 10f;
        float acc = 0f;
        float t = 0f;
        int frame = 0;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            acc += Time.unscaledDeltaTime;
            if (acc >= 0.1f)
            {
                acc = 0f;
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                if (persp)
                {
                    cam.transform.rotation = baseRot * Quaternion.Euler(0f, Mathf.Lerp(-4f, 4f, k), 0f);
                    cam.transform.position = basePos + baseRot * new Vector3(
                        Mathf.Lerp(-6f, 6f, k), 0f, Mathf.Lerp(0f, 10f, k));
                }
                else
                {
                    Vector3 center = Vector3.Lerp(a, b, k);
                    cam.transform.rotation = rot;
                    cam.transform.position = center - fwd * 120f;
                }
                var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = rt;
                var tex = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, "frame_" + frame.ToString("0000") + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                frame++;
            }
            yield return null;
        }
        File.WriteAllText(Path.Combine(dir, "video.json"),
            "{\"frames\":" + frame + ",\"fps\":10,\"seconds\":" + duration + ",\"resolution\":\"1280x720\"}");
        Debug.Log("[P0VideoProbe] frames=" + frame);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }
}
