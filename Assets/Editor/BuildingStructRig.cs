// BuildingStructRig.cs
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>四栋试点的结构灰模：屋顶/门窗/楼梯/阳台/立柱/柜台等真实结构，输出剪影/深度/色块。</summary>
public static class BuildingStructRig
{
    private class Part
    {
        public Renderer renderer;
        public Color color;
    }

    public static string RenderAll(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var root = new GameObject("[StructRig]");
        var camGo = new GameObject("[StructCam]");
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowHDR = false;
        cam.allowMSAA = false;

        float az = 45f * Mathf.Deg2Rad, el = 30f * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el));

        var whiteMat = new Material(Shader.Find("Unlit/Color")) { color = Color.white };
        var depthMat = new Material(Shader.Find("Hidden/IsoDepth"));
        depthMat.SetFloat("_Near", 5.2f);
        depthMat.SetFloat("_Far", 6.8f);
        var blockMats = new Dictionary<Color, Material>();

        var report = new System.Text.StringBuilder();
        var dims = new System.Text.StringBuilder();
        dims.Append("{");
        bool first = true;
        string[] names = { "Resident_01_final", "Resident_02_final", "Resident_04_final", "Shop_4" };
        foreach (string name in names)
        {
            var parts = new List<Part>();
            var model = Build(name, root.transform, parts);
            var b = parts[0].renderer.bounds;
            foreach (var p in parts) b.Encapsulate(p.renderer.bounds);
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
            int w = RoundUp8(Mathf.Max(512, Mathf.CeilToInt(2f * halfW * 500f * 1.10f)));
            int h = RoundUp8(Mathf.Max(256, Mathf.CeilToInt(2f * halfH * 500f * 1.10f)));
            cam.orthographicSize = h / 1000f;

            foreach (var p in parts) p.renderer.sharedMaterial = whiteMat;
            Render(cam, w, h, Path.Combine(outDir, name + "_sil.png"));
            foreach (var p in parts) p.renderer.sharedMaterial = depthMat;
            Render(cam, w, h, Path.Combine(outDir, name + "_depth.png"));
            foreach (var p in parts)
            {
                Material m;
                if (!blockMats.TryGetValue(p.color, out m))
                {
                    m = new Material(Shader.Find("Unlit/Color")) { color = p.color };
                    blockMats[p.color] = m;
                }
                p.renderer.sharedMaterial = m;
            }
            Render(cam, w, h, Path.Combine(outDir, name + "_block.png"));

            report.AppendLine(name + " ok " + w + "x" + h);
            dims.Append(first ? "" : ", ");
            dims.Append("\"" + name + "\": [" + w + ", " + h + "]");
            first = false;
            Object.DestroyImmediate(model);
        }
        dims.Append("}");
        File.WriteAllText(Path.Combine(outDir, "dims.json"), dims.ToString());

        Object.DestroyImmediate(root);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(whiteMat);
        Object.DestroyImmediate(depthMat);
        foreach (var m in blockMats.Values) Object.DestroyImmediate(m);
        return report.ToString();
    }

    private static int RoundUp8(int n) { return ((n + 7) / 8) * 8; }

    private static void Render(Camera cam, int w, int h, string path)
    {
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

    private static readonly Color WOOD = new Color(0.55f, 0.42f, 0.30f);
    private static readonly Color WOOD_DARK = new Color(0.38f, 0.28f, 0.20f);
    private static readonly Color ROOF_BLUE = new Color(0.36f, 0.40f, 0.55f);
    private static readonly Color THATCH = new Color(0.42f, 0.50f, 0.34f);
    private static readonly Color STONE = new Color(0.62f, 0.60f, 0.54f);
    private static readonly Color STONE_DARK = new Color(0.48f, 0.46f, 0.42f);
    private static readonly Color DARK = new Color(0.10f, 0.09f, 0.08f);
    private static readonly Color DOOR = new Color(0.34f, 0.24f, 0.17f);
    private static readonly Color CLOTH_A = new Color(0.82f, 0.46f, 0.22f);
    private static readonly Color CLOTH_B = new Color(0.90f, 0.84f, 0.68f);

    private static GameObject Build(string name, Transform parent, List<Part> parts)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        switch (name)
        {
            case "Resident_01_final": BuildPingfang(go.transform, parts); break;
            case "Resident_02_final": BuildStilt(go.transform, parts); break;
            case "Resident_04_final": BuildTower(go.transform, parts); break;
            case "Shop_4": BuildFishStall(go.transform, parts); break;
        }
        return go;
    }

    private static void AddBox(Transform parent, List<Part> parts, Vector3 size, Vector3 pos, Color color)
    {
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(b.GetComponent<Collider>());
        b.transform.SetParent(parent, false);
        b.transform.localScale = size;
        b.transform.localPosition = pos;
        var r = b.GetComponent<Renderer>();
        r.sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = color };
        parts.Add(new Part { renderer = r, color = color });
    }

    private static void AddDisc(Transform parent, List<Part> parts, float radius, float depth, Vector3 pos, Color color, bool onXFace = false)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(c.GetComponent<Collider>());
        c.transform.SetParent(parent, false);
        c.transform.localRotation = onXFace ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
        c.transform.localScale = new Vector3(radius * 2f, depth * 0.5f, radius * 2f);
        c.transform.localPosition = pos;
        var r = c.GetComponent<Renderer>();
        r.sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = color };
        parts.Add(new Part { renderer = r, color = color });
    }

    private static void AddGable(Transform parent, List<Part> parts, float w, float d, float h, Vector3 pos, Color color)
    {
        var roof = new GameObject("Roof");
        roof.transform.SetParent(parent, false);
        var mf = roof.AddComponent<MeshFilter>();
        var mr = roof.AddComponent<MeshRenderer>();
        mf.sharedMesh = Gable(w, d, h);
        roof.transform.localPosition = pos;
        mr.sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = color };
        parts.Add(new Part { renderer = mr, color = color });
    }

    private static Mesh Gable(float w, float d, float h)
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

    private static void BuildPingfang(Transform t, List<Part> parts)
    {
        AddBox(t, parts, new Vector3(0.8f, 0.8f, 0.62f), new Vector3(0f, 0f, 0.31f), WOOD);
        // 楼层横带
        AddBox(t, parts, new Vector3(0.82f, 0.82f, 0.03f), new Vector3(0f, 0f, 0.45f), WOOD_DARK);
        // 正面（-Y）两窗一门
        AddBox(t, parts, new Vector3(0.13f, 0.03f, 0.20f), new Vector3(-0.18f, 0.405f, 0.42f), DARK);
        AddBox(t, parts, new Vector3(0.13f, 0.03f, 0.20f), new Vector3(0.18f, 0.405f, 0.42f), DARK);
        AddBox(t, parts, new Vector3(0.16f, 0.03f, 0.24f), new Vector3(0f, 0.405f, 0.14f), DOOR);
        // 门阶
        for (int i = 0; i < 3; i++)
            AddBox(t, parts, new Vector3(0.22f, 0.08f, 0.05f), new Vector3(0f, 0.46f + i * 0.07f, 0.03f + (2 - i) * 0.03f), STONE);
        // 墙面原木横线（提供木纹线索）
        for (int i = 0; i < 8; i++)
        {
            float z = 0.06f + i * 0.07f;
            AddBox(t, parts, new Vector3(0.82f, 0.006f, 0.012f), new Vector3(0f, 0.402f, z), DARK);
            AddBox(t, parts, new Vector3(0.006f, 0.82f, 0.012f), new Vector3(0.402f, 0f, z), DARK);
        }
        // 蓝瓦双坡屋顶（脊沿 X）+ 深色木山墙封住两端
        AddGable(t, parts, 0.88f, 0.88f, 0.26f, new Vector3(0f, 0f, 0.62f), ROOF_BLUE);
        AddGable(t, parts, 0.02f, 0.88f, 0.26f, new Vector3(0.445f, 0f, 0.62f), WOOD_DARK);
        AddGable(t, parts, 0.02f, 0.88f, 0.26f, new Vector3(-0.445f, 0f, 0.62f), WOOD_DARK);
        // 烟囱
        AddBox(t, parts, new Vector3(0.10f, 0.10f, 0.38f), new Vector3(0.18f, 0.10f, 0.80f), STONE_DARK);
    }

    private static void BuildStilt(Transform t, List<Part> parts)
    {
        // 四桩
        float inset = 0.32f;
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
                AddBox(t, parts, new Vector3(0.08f, 0.08f, 0.34f), new Vector3(sx * inset, sy * inset, 0.17f), WOOD_DARK);
        // 平台 + 栏杆
        AddBox(t, parts, new Vector3(0.8f, 0.8f, 0.04f), new Vector3(0f, 0f, 0.36f), WOOD);
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
                AddBox(t, parts, new Vector3(0.04f, 0.04f, 0.14f), new Vector3(sx * 0.38f, sy * 0.38f, 0.45f), WOOD_DARK);
        AddBox(t, parts, new Vector3(0.04f, 0.76f, 0.04f), new Vector3(0.38f, 0f, 0.48f), WOOD_DARK);
        // 屋体 + 门窗
        AddBox(t, parts, new Vector3(0.54f, 0.54f, 0.42f), new Vector3(0f, 0.06f, 0.59f), WOOD);
        AddBox(t, parts, new Vector3(0.12f, 0.03f, 0.18f), new Vector3(-0.10f, 0.345f, 0.50f), DOOR);
        AddBox(t, parts, new Vector3(0.10f, 0.03f, 0.10f), new Vector3(0.12f, 0.345f, 0.62f), DARK);
        AddBox(t, parts, new Vector3(0.03f, 0.10f, 0.10f), new Vector3(0.285f, 0.06f, 0.62f), DARK);
        // 梯子（正面 +Y）
        AddBox(t, parts, new Vector3(0.03f, 0.03f, 0.52f), new Vector3(0.10f, 0.44f, 0.26f), WOOD_DARK);
        AddBox(t, parts, new Vector3(0.03f, 0.03f, 0.52f), new Vector3(0.24f, 0.44f, 0.26f), WOOD_DARK);
        for (int i = 0; i < 5; i++)
            AddBox(t, parts, new Vector3(0.14f, 0.03f, 0.03f), new Vector3(0.17f, 0.44f, 0.08f + i * 0.10f), WOOD_DARK);
        // 大茅草屋顶（脊沿 X，大出檐）
        AddGable(t, parts, 0.95f, 0.95f, 0.32f, new Vector3(0f, 0.06f, 0.80f), THATCH);
    }

    private static void BuildTower(Transform t, List<Part> parts)
    {
        AddBox(t, parts, new Vector3(0.8f, 0.8f, 1.10f), new Vector3(0f, 0f, 0.55f), STONE);
        // 石砌横带
        AddBox(t, parts, new Vector3(0.82f, 0.82f, 0.02f), new Vector3(0f, 0f, 0.36f), STONE_DARK);
        AddBox(t, parts, new Vector3(0.82f, 0.82f, 0.02f), new Vector3(0f, 0f, 0.72f), STONE_DARK);
        // 雉堞
        float f = 0.8f, step = f / 4f;
        for (int i = 0; i < 4; i++)
        {
            float p = -f * 0.5f + step * (i + 0.5f);
            AddBox(t, parts, new Vector3(step * 0.55f, 0.05f, 0.09f), new Vector3(p, f * 0.5f - 0.025f, 1.145f), STONE);
            AddBox(t, parts, new Vector3(step * 0.55f, 0.05f, 0.09f), new Vector3(p, -f * 0.5f + 0.025f, 1.145f), STONE);
            AddBox(t, parts, new Vector3(0.05f, step * 0.55f, 0.09f), new Vector3(f * 0.5f - 0.025f, p, 1.145f), STONE);
            AddBox(t, parts, new Vector3(0.05f, step * 0.55f, 0.09f), new Vector3(-f * 0.5f + 0.025f, p, 1.145f), STONE);
        }
        // 拱窗（凹槽+拱顶圆盘），两面
        // +Y 面两拱窗
        AddBox(t, parts, new Vector3(0.14f, 0.03f, 0.24f), new Vector3(-0.18f, 0.405f, 0.80f), DARK);
        AddDisc(t, parts, 0.07f, 0.03f, new Vector3(-0.18f, 0.405f, 0.92f), DARK);
        AddBox(t, parts, new Vector3(0.14f, 0.03f, 0.24f), new Vector3(0.18f, 0.405f, 0.80f), DARK);
        AddDisc(t, parts, 0.07f, 0.03f, new Vector3(0.18f, 0.405f, 0.92f), DARK);
        // +X 面两拱窗
        AddBox(t, parts, new Vector3(0.03f, 0.14f, 0.24f), new Vector3(0.405f, -0.18f, 0.80f), DARK);
        AddDisc(t, parts, 0.07f, 0.03f, new Vector3(0.405f, -0.18f, 0.92f), DARK, true);
        AddBox(t, parts, new Vector3(0.03f, 0.14f, 0.24f), new Vector3(0.405f, 0.18f, 0.80f), DARK);
        AddDisc(t, parts, 0.07f, 0.03f, new Vector3(0.405f, 0.18f, 0.92f), DARK, true);
        // 底部拱形通道（+Y）+ 拱顶
        AddBox(t, parts, new Vector3(0.26f, 0.03f, 0.30f), new Vector3(0f, 0.405f, 0.15f), DARK);
        AddDisc(t, parts, 0.13f, 0.03f, new Vector3(0f, 0.405f, 0.30f), DARK);
        // 阳台（+Y 面）
        AddBox(t, parts, new Vector3(0.26f, 0.16f, 0.04f), new Vector3(-0.10f, 0.46f, 0.52f), STONE);
        AddBox(t, parts, new Vector3(0.26f, 0.03f, 0.14f), new Vector3(-0.10f, 0.54f, 0.61f), STONE_DARK);
    }

    private static void BuildFishStall(Transform t, List<Part> parts)
    {
        // 四柱
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
                AddBox(t, parts, new Vector3(0.07f, 0.07f, 0.62f), new Vector3(sx * 0.36f, sy * 0.36f, 0.31f), WOOD_DARK);
        // 条纹布雨棚 + 垂边
        AddBox(t, parts, new Vector3(0.92f, 0.92f, 0.05f), new Vector3(0f, 0f, 0.645f), CLOTH_B);
        int stripes = 6;
        float sw = 0.92f / stripes;
        for (int i = 0; i < stripes; i++)
        {
            float x = -0.46f + sw * (i + 0.5f);
            Color c = (i % 2 == 0) ? CLOTH_A : CLOTH_B;
            AddBox(t, parts, new Vector3(sw, 0.92f, 0.015f), new Vector3(x, 0f, 0.675f), c);
            AddBox(t, parts, new Vector3(sw, 0.02f, 0.14f), new Vector3(x, 0.455f, 0.59f), c);
        }
        // 开放式柜台（台面+前板+层板）
        AddBox(t, parts, new Vector3(0.72f, 0.30f, 0.30f), new Vector3(0f, 0.18f, 0.15f), WOOD);
        AddBox(t, parts, new Vector3(0.76f, 0.34f, 0.03f), new Vector3(0f, 0.18f, 0.315f), WOOD_DARK);
        AddBox(t, parts, new Vector3(0.72f, 0.03f, 0.10f), new Vector3(0f, 0.335f, 0.10f), WOOD_DARK);
        // 鱼箱
        AddBox(t, parts, new Vector3(0.16f, 0.14f, 0.10f), new Vector3(-0.20f, 0.18f, 0.42f), WOOD_DARK);
        AddBox(t, parts, new Vector3(0.16f, 0.14f, 0.10f), new Vector3(0.02f, 0.18f, 0.42f), WOOD_DARK);
        AddBox(t, parts, new Vector3(0.16f, 0.14f, 0.10f), new Vector3(0.24f, 0.18f, 0.42f), WOOD_DARK);
        // 吊牌
        AddBox(t, parts, new Vector3(0.12f, 0.02f, 0.10f), new Vector3(0.36f, 0.40f, 0.40f), CLOTH_A);
    }
}
