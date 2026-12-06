// IsoRefRig.cs
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>建筑透视基准参考：正交相机 az45°/el30°（地面轴 ±26.565°），输出深度/剪影/灰模。</summary>
public static class IsoRefRig
{
    private struct Spec
    {
        public string name;
        public int canvasW;
        public int canvasH;
        public float footprint;
        public float bodyH;
        public float roofH;
        public bool round;
        public float yShift;
    }

    // 网格单位：1 格 0.2；4×4 占 0.8，8×8 占 1.6，2×2 占 0.4
    private static readonly Spec[] Specs =
    {
        new Spec { name = "Resident_01_final", canvasW = 640, canvasH = 754, footprint = 0.8f, bodyH = 0.82f, roofH = 0.24f },
        new Spec { name = "Resident_02_final", canvasW = 640, canvasH = 805, footprint = 0.8f, bodyH = 0.78f, roofH = 0.26f },
        new Spec { name = "Resident_03_final", canvasW = 640, canvasH = 565, footprint = 0.8f, bodyH = 0.55f, roofH = 0.22f },
        new Spec { name = "Resident_04_final", canvasW = 640, canvasH = 721, footprint = 0.8f, bodyH = 1.25f, roofH = 0f },
        new Spec { name = "Resident_05_final", canvasW = 640, canvasH = 528, footprint = 0.8f, bodyH = 0.38f, roofH = 0f },
        new Spec { name = "Resident_07_final", canvasW = 640, canvasH = 565, footprint = 0.8f, bodyH = 0.72f, roofH = 0.3f },
        new Spec { name = "Shop_1", canvasW = 640, canvasH = 602, footprint = 0.8f, bodyH = 0.5f, roofH = 0.2f },
        new Spec { name = "Shop_2", canvasW = 640, canvasH = 620, footprint = 0.8f, bodyH = 0.48f, roofH = 0.24f },
        new Spec { name = "Shop_3", canvasW = 640, canvasH = 601, footprint = 0.8f, bodyH = 0.46f, roofH = 0.24f },
        new Spec { name = "Shop_4", canvasW = 640, canvasH = 587, footprint = 0.8f, bodyH = 0.46f, roofH = 0.22f },
        new Spec { name = "Shop_5", canvasW = 640, canvasH = 539, footprint = 0.8f, bodyH = 0.42f, roofH = 0.2f },
        new Spec { name = "Shop_6", canvasW = 640, canvasH = 613, footprint = 0.8f, bodyH = 0.5f, roofH = 0.26f },
        new Spec { name = "Farmland_00_final", canvasW = 640, canvasH = 299, footprint = 0.8f, bodyH = 0.05f, roofH = 0f },
        new Spec { name = "Decoration_01", canvasW = 512, canvasH = 567, footprint = 0.4f, bodyH = 0.9f, roofH = 0f, round = true },
        new Spec { name = "Decoration_02", canvasW = 900, canvasH = 1384, footprint = 1.6f, bodyH = 0.55f, roofH = 0f, round = true },
        new Spec { name = "Decoration_03", canvasW = 900, canvasH = 1797, footprint = 1.6f, bodyH = 0.9f, roofH = 0f, round = true },
        new Spec { name = "Decoration_04", canvasW = 512, canvasH = 567, footprint = 0.4f, bodyH = 0.9f, roofH = 0f, round = true },
        new Spec { name = "Tower", canvasW = 640, canvasH = 792, footprint = 0.8f, bodyH = 1.1f, roofH = 0f },
    };

    public static string RenderAll(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var root = new GameObject("[IsoRefRig]");
        var camGo = new GameObject("[IsoRefCam]");
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowHDR = false;
        cam.allowMSAA = false;

        var lightGo = new GameObject("[IsoRefLight]");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

        var flatMat = new Material(Shader.Find("Standard")) { color = new Color(0.74f, 0.72f, 0.68f) };
        var whiteMat = new Material(Shader.Find("Unlit/Color")) { color = Color.white };
        var depthMat = new Material(Shader.Find("Hidden/IsoDepth"));
        depthMat.SetFloat("_Near", 5.2f);
        depthMat.SetFloat("_Far", 6.8f);

        float az = 45f * Mathf.Deg2Rad, el = 30f * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el));

        var report = new System.Text.StringBuilder();
        foreach (Spec spec in Specs)
        {
            var model = BuildModel(root.transform, spec);
            var renderers = model.GetComponentsInChildren<Renderer>();
            float top = spec.bodyH + spec.roofH;
            Vector3 target = new Vector3(0f, 0f, top * 0.5f);
            cam.orthographicSize = spec.canvasH / 1000f; // 500 px/单位，与贴图 PPU100×prefab0.2 一致
            cam.transform.position = target + dir * 6f;
            cam.transform.LookAt(target, Vector3.forward);

            RenderPass(cam, renderers, whiteMat, spec, Path.Combine(outDir, spec.name + "_sil.png"));
            RenderPass(cam, renderers, depthMat, spec, Path.Combine(outDir, spec.name + "_depth.png"));
            light.enabled = true;
            RenderPass(cam, renderers, flatMat, spec, Path.Combine(outDir, spec.name + "_flat.png"));
            light.enabled = false;
            report.AppendLine(spec.name + " ok");
            Object.DestroyImmediate(model);
        }
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(lightGo);
        Object.DestroyImmediate(flatMat);
        Object.DestroyImmediate(whiteMat);
        Object.DestroyImmediate(depthMat);
        return report.ToString();
    }

    private static GameObject BuildModel(Transform parent, Spec spec)
    {
        var go = new GameObject(spec.name);
        go.transform.SetParent(parent, false);
        if (spec.round)
        {
            var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(cyl.GetComponent<Collider>());
            cyl.transform.SetParent(go.transform, false);
            // Unity Cylinder：高 2、直径 1，轴为 Y；转到 Z 轴并缩放
            cyl.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            cyl.transform.localScale = new Vector3(spec.footprint, spec.bodyH * 0.5f, spec.footprint);
            cyl.transform.localPosition = new Vector3(0f, 0f, spec.bodyH * 0.5f);
            return go;
        }
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(box.GetComponent<Collider>());
        box.transform.SetParent(go.transform, false);
        box.transform.localScale = new Vector3(spec.footprint, spec.footprint, spec.bodyH);
        box.transform.localPosition = new Vector3(0f, 0f, spec.bodyH * 0.5f);
        if (spec.roofH > 0.01f)
        {
            var roof = new GameObject("Roof");
            roof.transform.SetParent(go.transform, false);
            var mf = roof.AddComponent<MeshFilter>();
            var mr = roof.AddComponent<MeshRenderer>();
            mf.sharedMesh = BuildGable(spec.footprint * 1.08f, spec.footprint * 1.08f, spec.roofH);
            roof.transform.localPosition = new Vector3(0f, 0f, spec.bodyH);
        }
        return go;
    }

    // 三角棱柱屋顶：脊线沿 X
    private static Mesh BuildGable(float w, float d, float h)
    {
        var m = new Mesh();
        float x = w * 0.5f, y = d * 0.5f;
        m.vertices = new[]
        {
            new Vector3(-x, -y, 0), new Vector3(-x, y, 0), new Vector3(-x, 0, h),
            new Vector3(x, -y, 0), new Vector3(x, y, 0), new Vector3(x, 0, h),
        };
        m.triangles = new[]
        {
            0, 2, 1, 3, 4, 5,
            0, 3, 5, 0, 5, 2,
            1, 2, 5, 1, 5, 4,
            0, 1, 4, 0, 4, 3,
        };
        m.RecalculateNormals();
        return m;
    }

    private static void RenderPass(Camera cam, Renderer[] renderers, Material mat, Spec spec, string path)
    {
        foreach (Renderer r in renderers) r.sharedMaterial = mat;
        var rt = new RenderTexture(spec.canvasW, spec.canvasH, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(spec.canvasW, spec.canvasH, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, spec.canvasW, spec.canvasH), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        File.WriteAllBytes(path, ImageConversion.EncodeToPNG(tex));
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }
}
