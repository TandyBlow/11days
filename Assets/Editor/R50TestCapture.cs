using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class R50TestCapture
{
    public static void Capture()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/StrataShowcase/IslandStageR49B.unity", OpenSceneMode.Single);
            HideLegacy();
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/StrataShowcase/Art/R50/Village.fbx");
            if (fbx == null)
            {
                AssetDatabase.ImportAsset("Assets/StrataShowcase/Art/R50/Village.fbx", ImportAssetOptions.ForceUpdate);
                fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/StrataShowcase/Art/R50/Village.fbx");
            }
            if (fbx == null) throw new System.Exception("Village.fbx not found");
            float groundY = 0.75f;
            if (Physics.Raycast(new Vector3(0.60f, 20f, -4.01f), Vector3.down, out var hit, 100f))
            {
                groundY = hit.point.y;
                Debug.Log("R50 ground hit " + hit.collider.name + " y=" + groundY);
            }
            else
            {
                Debug.LogWarning("R50 no ground collider at anchor; using 0.75");
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            go.name = "R50 Village";
            go.transform.position = new Vector3(0.60f, groundY, -4.01f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            go.transform.localScale = Vector3.one;

            // 农田组跟随地形高度
            Transform soil = null;
            var fieldParts = new System.Collections.Generic.List<Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("R50_SoilFloor")) soil = t;
                if (t.name.StartsWith("R50_Crop") || t.name.StartsWith("R50_SoilFloor") || t.name.StartsWith("Prop_WoodenFence_Single"))
                    fieldParts.Add(t);
            }
            Debug.Log("R50 field parts=" + fieldParts.Count + " soil=" + (soil != null));
            if (soil != null && soil.GetComponent<Renderer>() != null)
            {
                Bounds b = soil.GetComponent<Renderer>().bounds;
                float terrainTop = float.MinValue;
                foreach (var cx in new[] { b.min.x, b.max.x })
                    foreach (var cz in new[] { b.min.z, b.max.z })
                        if (Physics.Raycast(new Vector3(cx, 20f, cz), Vector3.down, out var fh, 100f))
                            terrainTop = Mathf.Max(terrainTop, fh.point.y);
                if (terrainTop > float.MinValue)
                {
                    float delta = terrainTop + 0.005f - b.min.y;
                    Debug.Log("R50 field soilY=" + b.min.y.ToString("F3") + " terrainMax=" + terrainTop.ToString("F3") + " delta=" + delta.ToString("F3"));
                    if (Mathf.Abs(delta) > 0.005f)
                        foreach (var t in fieldParts) t.position += Vector3.up * delta;
                }
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                foreach (var c in Object.FindObjectsOfType<Camera>())
                {
                    if (c.name.Contains("Island")) { cam = c; break; }
                }
            }
            if (cam == null) throw new System.Exception("Island camera not found");
            var cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
            var target = go.transform.position + Vector3.up * 0.55f;
            var rot = Quaternion.Euler(30f, 0f, 0f);
            cam.transform.SetPositionAndRotation(target - rot * Vector3.forward * 20f, rot);
            cam.orthographic = true;
            cam.orthographicSize = 3.4875f;
            cam.aspect = 16f / 9f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            foreach (var l in Object.FindObjectsOfType<Light>())
            {
                if (l.type == LightType.Directional)
                    Debug.Log("R50 SUN " + l.name + " euler=" + l.transform.eulerAngles
                        + " color=" + l.color + " intensity=" + l.intensity + " shadow=" + l.shadowStrength);
            }

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../ArtReview_R50/village/rt_village_1920.png"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log("R50 test capture saved " + path);
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }
    public static void CaptureEmpty()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/StrataShowcase/IslandStageR49B.unity", OpenSceneMode.Single);
            HideLegacy();
            Camera cam = Camera.main;
            if (cam == null)
            {
                foreach (var c in Object.FindObjectsOfType<Camera>())
                {
                    if (c.name.Contains("Island")) { cam = c; break; }
                }
            }
            if (cam == null) throw new System.Exception("Island camera not found");
            var cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
            var target = new Vector3(0.60f, 0.7514f, -4.01f) + Vector3.up * 0.55f;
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
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../ArtReview_R50/village/island_empty_1920.png"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log("R50 empty island saved " + path);
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    static void HideLegacy()
    {
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
        {
            string n = t.name;
            if (n.StartsWith("Resident_") || n.StartsWith("Commercial_") || n.StartsWith("FarmLand_")
                || n.StartsWith("Road_") || n.StartsWith("Shadow") || n.StartsWith("R49B")
                || n.StartsWith("R49 Pilot") || n.StartsWith("Decoration_04") || n.StartsWith("Decoration_02")
                || n.StartsWith("Decoration_03") || n == "Contact shadows" || n == "Pilot Shadow")
            {
                t.gameObject.SetActive(false);
            }
        }
        // 村庄范围内的旧树苗穿模，隐藏
        foreach (var sr in Object.FindObjectsOfType<SpriteRenderer>(true))
        {
            var p = sr.transform.position;
            if (sr.name.StartsWith("Decoration_01")
                && Mathf.Abs(p.x - 0.60f) < 2.2f && Mathf.Abs(p.z + 4.01f) < 0.9f)
                sr.gameObject.SetActive(false);
        }
    }
}
