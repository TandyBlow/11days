// WaterlineField.cs
using UnityEngine;

public static class WaterlineField
{
    public const int SrcW = 1671;
    public const int SrcH = 941;
    public const float LineY = 491f;
    public const float CameraSize = 5.4f;
    public static readonly float Unit = (CameraSize * 2f) / SrcH;

    public static float WorldX(float px) => (px - SrcW * 0.5f) * Unit;
    public static float WorldY(float py) => (SrcH * 0.5f - py) * Unit;
    public static float WaterlineY => WorldY(LineY);

    public static Shader LoadShader(string name)
    {
        var shader = Resources.Load<Shader>("Waterline/Shaders/" + name);
        if (shader == null) Debug.LogError("[Waterline] missing shader " + name);
        return shader;
    }

    public static Material NewMaterial(Shader shader)
    {
        if (shader == null) return null;
        return new Material(shader) { hideFlags = HideFlags.DontSave };
    }

    public static Mesh Quad(float width, float height)
    {
        var mesh = new Mesh { name = "WaterlineQuad" };
        float x = width * 0.5f;
        float y = height * 0.5f;
        mesh.vertices = new[]
        {
            new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f),
            new Vector3(x, y, 0f), new Vector3(-x, y, 0f)
        };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh Grid(float width, float height, int cols, int rows, Texture2D weights, Texture2D motion)
    {
        var mesh = new Mesh { name = "WaterlineCharGrid" };
        int vx = cols + 1;
        int vy = rows + 1;
        var vertices = new Vector3[vx * vy];
        var uvs = new Vector2[vx * vy];
        var uv2 = new Vector2[vx * vy];
        var uv3 = new Vector2[vx * vy];
        var colors = new Color[vx * vy];
        int texW = weights != null ? weights.width : 1;
        int texH = weights != null ? weights.height : 1;
        int motW = motion != null ? motion.width : 1;
        int motH = motion != null ? motion.height : 1;

        for (int row = 0; row < vy; row++)
        {
            float v = row / (float)rows;
            for (int col = 0; col < vx; col++)
            {
                float u = col / (float)cols;
                int idx = row * vx + col;
                vertices[idx] = new Vector3((u - 0.5f) * width, (v - 0.5f) * height, 0f);
                uvs[idx] = new Vector2(u, v);
                Color w = Color.black;
                Color m = Color.black;
                if (weights != null)
                {
                    int px = Mathf.Clamp(Mathf.RoundToInt(u * (texW - 1)), 0, texW - 1);
                    int py = Mathf.Clamp(Mathf.RoundToInt(v * (texH - 1)), 0, texH - 1);
                    w = weights.GetPixel(px, py);
                }
                if (motion != null)
                {
                    int px = Mathf.Clamp(Mathf.RoundToInt(u * (motW - 1)), 0, motW - 1);
                    int py = Mathf.Clamp(Mathf.RoundToInt(v * (motH - 1)), 0, motH - 1);
                    m = motion.GetPixel(px, py);
                }
                colors[idx] = new Color(w.r, w.g, w.b, 1f);
                uv2[idx] = new Vector2(m.r, m.g);
                uv3[idx] = new Vector2(m.b, m.a);
            }
        }

        var triangles = new int[cols * rows * 6];
        int t = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                int a = row * vx + col;
                triangles[t++] = a;
                triangles[t++] = a + vx;
                triangles[t++] = a + vx + 1;
                triangles[t++] = a;
                triangles[t++] = a + vx + 1;
                triangles[t++] = a + 1;
            }
        }

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.uv2 = uv2;
        mesh.uv3 = uv3;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(width + 2f, height + 2f, 1f));
        return mesh;
    }

    public static GameObject RendererObject(string name, Mesh mesh, Material material, int order, Transform parent)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        if (parent != null) go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sortingOrder = order;
        return go;
    }

    public static Texture2D LoadTexture(string name)
    {
        var tex = Resources.Load<Texture2D>("Waterline/" + name);
        if (tex == null) Debug.LogError("[Waterline] missing texture " + name);
        return tex;
    }

    public static Sprite LoadSprite(string name)
    {
        var sprite = Resources.Load<Sprite>("Waterline/" + name);
        if (sprite == null)
        {
            var tex = LoadTexture(name);
            if (tex != null)
                sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        return sprite;
    }
}
