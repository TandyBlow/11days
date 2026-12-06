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
        public float stiltH;      // 架空高度（高脚屋）
        public bool battlement;   // 顶部雉堞
        public bool chimney;      // 屋顶烟囱
    }

    // 网格单位：1 格 0.2；4×4 占 0.8，8×8 占 1.6，2×2 占 0.4
    private static readonly Spec[] Specs =
    {
        new Spec { name = "Resident_01_final", canvasW = 640, canvasH = 754, footprint = 0.8f, bodyH = 0.82f, roofH = 0.24f, chimney = true },
        new Spec { name = "Resident_02_final", canvasW = 640, canvasH = 805, footprint = 0.8f, bodyH = 0.78f, roofH = 0.26f, stiltH = 0.34f },
        new Spec { name = "Resident_03_final", canvasW = 640, canvasH = 565, footprint = 0.8f, bodyH = 0.55f, roofH = 0.22f },
        new Spec { name = "Resident_04_final", canvasW = 640, canvasH = 721, footprint = 0.8f, bodyH = 1.25f, roofH = 0f, battlement = true },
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

        float az = 45f * Mathf.Deg2Rad, el = 30f * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el));
        lightGo.transform.rotation = Quaternion.LookRotation(-dir); // 从相机侧打光，三面可见

        var flatMat = new Material(Shader.Find("Standard")) { color = new Color(0.74f, 0.72f, 0.68f) };
        var whiteMat = new Material(Shader.Find("Unlit/Color")) { color = Color.white };
        var depthMat = new Material(Shader.Find("Hidden/IsoDepth"));
        depthMat.SetFloat("_Near", 5.2f);
        depthMat.SetFloat("_Far", 6.8f);

        var report = new System.Text.StringBuilder();
        var dims = new System.Text.StringBuilder();
        dims.Append("{");
        bool firstDim = true;
        foreach (Spec spec in Specs)
        {
            var model = BuildModel(root.transform, spec);
            var renderers = model.GetComponentsInChildren<Renderer>();
            var b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            // 相机看向包围盒中心，按 500px/单位投影，留 10% 边距
            Vector3 target = b.center;
            cam.transform.position = target + dir * 6f;
            cam.transform.LookAt(target, Vector3.forward);
            float halfW = 0f, halfH = 0f;
            var vm = cam.worldToCameraMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 v = vm.MultiplyPoint3x4(c);
                halfW = Mathf.Max(halfW, Mathf.Abs(v.x));
                halfH = Mathf.Max(halfH, Mathf.Abs(v.y));
            }
            int w = RoundUp8(Mathf.Max(spec.canvasW, Mathf.CeilToInt(2f * halfW * 500f * 1.10f)));
            int h = RoundUp8(Mathf.Max(spec.canvasH, Mathf.CeilToInt(2f * halfH * 500f * 1.10f)));
            cam.orthographicSize = h / 1000f; // 500 px/单位，与贴图 PPU100×prefab0.2 一致

            RenderPass(cam, renderers, whiteMat, w, h, Path.Combine(outDir, spec.name + "_sil.png"));
            RenderPass(cam, renderers, depthMat, w, h, Path.Combine(outDir, spec.name + "_depth.png"));
            light.enabled = true;
            RenderPass(cam, renderers, flatMat, w, h, Path.Combine(outDir, spec.name + "_flat.png"));
            light.enabled = false;
            report.AppendLine(spec.name + " ok " + w + "x" + h);
            dims.Append(firstDim ? "" : ", ");
            dims.Append("\"" + spec.name + "\": [" + w + ", " + h + "]");
            firstDim = false;
            Object.DestroyImmediate(model);
        }
        dims.Append("}");
        File.WriteAllText(Path.Combine(outDir, "dims.json"), dims.ToString());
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
        box.transform.localPosition = new Vector3(0f, 0f, spec.stiltH + spec.bodyH * 0.5f);
        if (spec.stiltH > 0.01f)
        {
            float inset = spec.footprint * 0.5f - 0.06f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    AddBox(go.transform, new Vector3(0.1f, 0.1f, spec.stiltH),
                        new Vector3(sx * inset, sy * inset, spec.stiltH * 0.5f));
        }
        float top = spec.stiltH + spec.bodyH;
        if (spec.roofH > 0.01f)
        {
            var roof = new GameObject("Roof");
            roof.transform.SetParent(go.transform, false);
            var mf = roof.AddComponent<MeshFilter>();
            var mr = roof.AddComponent<MeshRenderer>();
            mf.sharedMesh = BuildGable(spec.footprint * 1.08f, spec.footprint * 1.08f, spec.roofH);
            roof.transform.localPosition = new Vector3(0f, 0f, top);
        }
        if (spec.chimney)
        {
            AddBox(go.transform, new Vector3(0.1f, 0.1f, 0.36f), new Vector3(0.16f, 0.04f, top + 0.1f));
        }
        if (spec.battlement)
        {
            float f = spec.footprint;
            int n = 4;
            float step = f / n;
            for (int i = 0; i < n; i++)
            {
                float p = -f * 0.5f + step * (i + 0.5f);
                AddBox(go.transform, new Vector3(step * 0.55f, 0.05f, 0.07f), new Vector3(p, f * 0.5f - 0.025f, top + 0.035f));
                AddBox(go.transform, new Vector3(step * 0.55f, 0.05f, 0.07f), new Vector3(p, -f * 0.5f + 0.025f, top + 0.035f));
                AddBox(go.transform, new Vector3(0.05f, step * 0.55f, 0.07f), new Vector3(f * 0.5f - 0.025f, p, top + 0.035f));
                AddBox(go.transform, new Vector3(0.05f, step * 0.55f, 0.07f), new Vector3(-f * 0.5f + 0.025f, p, top + 0.035f));
            }
        }
        return go;
    }

    private static void AddBox(Transform parent, Vector3 size, Vector3 localPos)
    {
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(b.GetComponent<Collider>());
        b.transform.SetParent(parent, false);
        b.transform.localScale = size;
        b.transform.localPosition = localPos;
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

    private static int RoundUp8(int n)
    {
        return ((n + 7) / 8) * 8;
    }

    private static void RenderPass(Camera cam, Renderer[] renderers, Material mat, int w, int h, string path)
    {
        foreach (Renderer r in renderers) r.sharedMaterial = mat;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        File.WriteAllBytes(path, ImageConversion.EncodeToPNG(tex));
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }
}
