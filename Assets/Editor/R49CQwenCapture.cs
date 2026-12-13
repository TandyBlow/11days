using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class R49CQwenCapture
{
    public static void Capture()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/StrataShowcase/IslandStageR49B.unity", OpenSceneMode.Single);
            var go = GameObject.Find("R49B Resident02 2D");
            if (go == null) throw new System.Exception("R02 pilot not found");
            var sr = go.GetComponent<SpriteRenderer>();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/StrataShowcase/Art/R49C/Alt/Qwen2509_2D.png");
            if (sr == null || sprite == null) throw new System.Exception("R02 renderer or Qwen sprite missing");
            sr.sprite = sprite;

            Camera cam = Camera.main;
            if (cam == null)
            {
                foreach (var c in Object.FindObjectsOfType<Camera>())
                {
                    if (c.name.Contains("Island")) { cam = c; break; }
                }
            }
            if (cam == null) throw new System.Exception("Stage camera not found");
            var cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
            var target = go.transform.position;
            var rot = Quaternion.Euler(30f, 0f, 0f);
            cam.transform.SetPositionAndRotation(target - rot * Vector3.forward * 20f, rot);
            cam.orthographic = true;
            cam.orthographicSize = 3.4875f;
            cam.aspect = 16f / 9f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../ArtReview_R49C/raw/unity/r02_unity_qwen2509.png"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log("R49C Qwen capture saved " + path);
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }
}
