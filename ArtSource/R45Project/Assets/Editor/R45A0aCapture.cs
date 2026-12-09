// R45 A0a: build a layered-material test on the B2 island and four R40 buildings,
// bake vertex curvature/AO masks, and capture per-mask/per-layer debug views.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class R45A0aCapture
{
    const string Content = "Assets/R45/Content";
    const string GenDir = Content + "/Generated";
    const string MatPath = "Assets/R45/Materials/A0a.mat";
    const string ScenePath = "Assets/R45/Scenes/R45Lab.unity";
    const float CurvatureScale = 20f;

    [MenuItem("R45/A0a Capture")]
    public static void Run()
    {
        PrepareImports();
        EditorSceneManager.OpenScene(ScenePath);
        var old = GameObject.Find("[R45A0a]");
        if (old != null) Object.DestroyImmediate(old);

        var root = new GameObject("[R45A0a]");
        var island = InstantiateFbx(Content + "/Island/island_b2.fbx", root.transform);
        var buildings = new List<GameObject>();
        foreach (var n in new[] { "bungalow", "hut", "shop", "tower" })
            buildings.Add(InstantiateFbx(Content + "/Buildings/" + n + ".fbx", root.transform));
        for (int i = 0; i < buildings.Count; i++)
            buildings[i].transform.position = new Vector3(-6f + i * 4f, 7f, -6f);

        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(Content + "/Island/island_ao.png");
        var islandMeshes = new HashSet<MeshFilter>(island != null ? island.GetComponentsInChildren<MeshFilter>() : new MeshFilter[0]);
        int baked = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (BakeMasks(mf.sharedMesh, islandMeshes.Contains(mf) ? ao : null, CurvatureScale)) baked++;
        }

        var baseTex = MakeNoiseColor("A0aBase", new Color(0.62f, 0.58f, 0.52f), 0.08f);
        var edgeTex = MakeNoiseColor("A0aEdge", new Color(0.88f, 0.72f, 0.48f), 0.10f);
        var mossTex = MakeNoiseColor("A0aMoss", new Color(0.38f, 0.55f, 0.25f), 0.12f);
        var baseNrm = MakeNormal("A0aBaseN", 0.35f);
        var edgeNrm = MakeNormal("A0aEdgeN", 0.15f);
        var mossNrm = MakeNormal("A0aMossN", 0.25f);
        var noise = MakeNoiseGray("A0aNoise");
        var mat = CreateMaterial(baseTex, baseNrm, edgeTex, edgeNrm, mossTex, mossNrm, noise);
        var meshes = root.GetComponentsInChildren<Renderer>();
        foreach (var r in meshes)
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }

        Diagnose(root, mat);
        Capture(root, mat);
        Debug.Log("[R45A0a] done baked=" + baked + " renderers=" + meshes.Length);
    }

    static void Diagnose(GameObject root, Material mat)
    {
        var island = root.transform.Find("island_b2");
        var mf = island != null ? island.GetComponentInChildren<MeshFilter>() : null;
        if (mf != null && mf.sharedMesh != null)
        {
            var m = mf.sharedMesh;
            var c = m.colors32;
            float rmin = 1f, rmax = 0f, gmin = 1f, gmax = 0f, bmin = 1f, bmax = 0f;
            foreach (var v in c)
            {
                rmin = Mathf.Min(rmin, v.r / 255f); rmax = Mathf.Max(rmax, v.r / 255f);
                gmin = Mathf.Min(gmin, v.g / 255f); gmax = Mathf.Max(gmax, v.g / 255f);
                bmin = Mathf.Min(bmin, v.b / 255f); bmax = Mathf.Max(bmax, v.b / 255f);
            }
            var r = island.GetComponentInChildren<Renderer>();
            Debug.Log("[R45A0a] island verts=" + m.vertexCount + " colors=" + c.Length +
                " r=" + rmin.ToString("F2") + "-" + rmax.ToString("F2") +
                " g=" + gmin.ToString("F2") + "-" + gmax.ToString("F2") +
                " b=" + bmin.ToString("F2") + "-" + bmax.ToString("F2") +
                " normals=" + m.normals.Length + " tangents=" + m.tangents.Length +
                " shader=" + (r.sharedMaterial != null ? r.sharedMaterial.shader.name : "null"));
        }
        int total = 0, notOurs = 0;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            total++;
            if (r.sharedMaterial == null || r.sharedMaterial.shader == null || r.sharedMaterial.shader.name != "R45/LayeredLit") notOurs++;
        }
        Debug.Log("[R45A0a] renderers=" + total + " notOurs=" + notOurs +
            " matShader=" + mat.shader.name + " debug=" + mat.GetFloat("_DebugView") + " vmask=" + mat.GetFloat("_UseVertexMask"));
    }

    static void PrepareImports()
    {
        foreach (var p in new[]
        {
            Content + "/Island/island_b2.fbx",
            Content + "/Buildings/bungalow.fbx",
            Content + "/Buildings/hut.fbx",
            Content + "/Buildings/shop.fbx",
            Content + "/Buildings/tower.fbx",
        })
        {
            var imp = AssetImporter.GetAtPath(p) as ModelImporter;
            if (imp == null) continue;
            if (!imp.isReadable || imp.importTangents != ModelImporterTangents.CalculateMikk)
            {
                imp.isReadable = true;
                imp.importTangents = ModelImporterTangents.CalculateMikk;
                imp.SaveAndReimport();
            }
        }
        var texImp = AssetImporter.GetAtPath(Content + "/Island/island_ao.png") as TextureImporter;
        if (texImp != null && !texImp.isReadable)
        {
            texImp.isReadable = true;
            texImp.SaveAndReimport();
        }
    }

    static GameObject InstantiateFbx(string path, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogError("[R45A0a] missing " + path); return null; }
        var go = Object.Instantiate(prefab, parent);
        go.name = Path.GetFileNameWithoutExtension(path);
        return go;
    }

    static bool BakeMasks(Mesh mesh, Texture2D ao, float scale)
    {
        if (mesh == null || !mesh.isReadable) return false;
        var verts = mesh.vertices;
        var normals = mesh.normals;
        var uvs = mesh.uv;
        var tris = mesh.triangles;
        if (verts.Length == 0 || normals.Length != verts.Length) return false;

        var adj = new List<int>[verts.Length];
        for (int i = 0; i < adj.Length; i++) adj[i] = new List<int>(4);
        for (int t = 0; t + 2 < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            adj[a].Add(b); adj[a].Add(c);
            adj[b].Add(a); adj[b].Add(c);
            adj[c].Add(a); adj[c].Add(b);
        }

        var edge = new float[verts.Length];
        var cavity = new float[verts.Length];
        var aoVal = new float[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            float sum = 0f;
            int n = 0;
            foreach (int j in adj[i])
            {
                var d = verts[j] - verts[i];
                if (d.sqrMagnitude > 1e-10f) { sum += Vector3.Dot(normals[i], d.normalized); n++; }
            }
            float curv = n > 0 ? sum / n : 0f;
            edge[i] = Mathf.Clamp01(-curv * scale);
            cavity[i] = Mathf.Clamp01(curv * scale);
            aoVal[i] = 1f;
            if (ao != null && ao.isReadable && uvs.Length == verts.Length)
                aoVal[i] = ao.GetPixelBilinear(uvs[i].x, uvs[i].y).r;
        }

        // Dihedral curvature so hard-edged split meshes still get edge masks.
        var faceN = new Vector3[tris.Length / 3];
        for (int t = 0; t + 2 < tris.Length; t += 3)
        {
            Vector3 fn = normals[tris[t]] + normals[tris[t + 1]] + normals[tris[t + 2]];
            faceN[t / 3] = fn.sqrMagnitude > 1e-8f ? fn.normalized : Vector3.up;
        }
        var owner = new Dictionary<(long, long), int>();
        var ownerTri = new List<int>();
        var ownerEdge = new List<int>();
        for (int t = 0; t + 2 < tris.Length; t += 3)
        {
            int ti = t / 3;
            for (int k = 0; k < 3; k++)
            {
                int ia = tris[t + k];
                int ib = tris[t + (k + 1) % 3];
                long ka = PosKey(verts[ia]);
                long kb = PosKey(verts[ib]);
                var key = (System.Math.Min(ka, kb), System.Math.Max(ka, kb));
                if (!owner.TryGetValue(key, out int oi))
                {
                    owner[key] = ownerTri.Count;
                    ownerTri.Add(ti);
                    ownerEdge.Add(k);
                    continue;
                }
                int ot = ownerTri[oi];
                int oe = ownerEdge[oi];
                float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(faceN[ot], faceN[ti]), -1f, 1f));
                if (ang < 0.05f) continue;
                int iq = tris[t + (k + 2) % 3];
                float side = Vector3.Dot(faceN[ot], verts[iq] - verts[tris[ot * 3 + oe]]);
                float score = Mathf.Clamp01(ang * 0.5f);
                int[] va = { ia, ib, tris[ot * 3 + oe], tris[ot * 3 + (oe + 1) % 3] };
                foreach (int vi in va)
                {
                    if (side < 0f) edge[vi] = Mathf.Max(edge[vi], score);
                    else cavity[vi] = Mathf.Max(cavity[vi], score);
                }
            }
        }

        // Hypothesis: widen wear bands with 2-hop max diffusion.
        for (int pass = 0; pass < 2; pass++)
        {
            var e2 = (float[])edge.Clone();
            var c2 = (float[])cavity.Clone();
            for (int i = 0; i < verts.Length; i++)
            {
                foreach (int j in adj[i])
                {
                    if (edge[j] * 0.6f > e2[i]) e2[i] = edge[j] * 0.6f;
                    if (cavity[j] * 0.6f > c2[i]) c2[i] = cavity[j] * 0.6f;
                }
            }
            edge = e2; cavity = c2;
        }

        var uv2 = new Vector2[verts.Length];
        var uv3 = new Vector2[verts.Length];
        var cols = new Color32[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            uv2[i] = new Vector2(edge[i], cavity[i]);
            uv3[i] = new Vector2(aoVal[i], 1f);
            cols[i] = new Color32((byte)(edge[i] * 255f), (byte)(cavity[i] * 255f), (byte)(aoVal[i] * 255f), 255);
        }
        mesh.uv2 = uv2;
        mesh.uv3 = uv3;
        mesh.colors32 = cols;
        mesh.RecalculateTangents();
        return true;
    }

    static long PosKey(Vector3 p)
    {
        long x = ((long)Mathf.Round(p.x * 1000f)) & 0x1FFFFF;
        long y = ((long)Mathf.Round(p.y * 1000f)) & 0x1FFFFF;
        long z = ((long)Mathf.Round(p.z * 1000f)) & 0x1FFFFF;
        return x | (y << 21) | (z << 42);
    }

    static Texture2D MakeNoiseColor(string name, Color tint, float amount)
    {
        var tex = NewTex(name, false);
        if (tex == null) return AssetDatabase.LoadAssetAtPath<Texture2D>(GenDir + "/" + name + ".asset");
        int s = tex.width;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.09f + 3.1f, y * 0.09f + 7.7f);
                float f = 1f + (n - 0.5f) * amount * 2f;
                tex.SetPixel(x, y, new Color(tint.r * f, tint.g * f, tint.b * f, 1f));
            }
        tex.Apply();
        return SaveTex(tex, name);
    }

    static Texture2D MakeNoiseGray(string name)
    {
        var tex = NewTex(name, true);
        if (tex == null) return AssetDatabase.LoadAssetAtPath<Texture2D>(GenDir + "/" + name + ".asset");
        int s = tex.width;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.07f + 11.2f, y * 0.07f + 5.3f);
                tex.SetPixel(x, y, new Color(n, n, n, 1f));
            }
        tex.Apply();
        return SaveTex(tex, name);
    }

    static Texture2D MakeNormal(string name, float strength)
    {
        var tex = NewTex(name, true);
        if (tex == null) return AssetDatabase.LoadAssetAtPath<Texture2D>(GenDir + "/" + name + ".asset");
        int s = tex.width;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float h = Mathf.PerlinNoise(x * 0.06f + 1.7f, y * 0.06f + 9.1f);
                float dx = Mathf.PerlinNoise((x + 1) * 0.06f + 1.7f, y * 0.06f + 9.1f) - h;
                float dy = Mathf.PerlinNoise(x * 0.06f + 1.7f, (y + 1) * 0.06f + 9.1f) - h;
                var n = new Vector3(-dx * strength * 20f, -dy * strength * 20f, 1f).normalized;
                tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
            }
        tex.Apply();
        return SaveTex(tex, name);
    }

    static Texture2D NewTex(string name, bool linear)
    {
        var tex = new Texture2D(256, 256, TextureFormat.RGBA32, true, linear);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    static Texture2D SaveTex(Texture2D tex, string name)
    {
        Directory.CreateDirectory(GenDir);
        string path = GenDir + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (old != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(tex, path);
        AssetDatabase.SaveAssets();
        return tex;
    }

    static Material CreateMaterial(Texture2D baseTex, Texture2D baseNrm, Texture2D edgeTex,
        Texture2D edgeNrm, Texture2D mossTex, Texture2D mossNrm, Texture2D noise)
    {
        Directory.CreateDirectory("Assets/R45/Materials");
        var sh = Shader.Find("R45/LayeredLit");
        if (sh == null) { Debug.LogError("[R45A0a] shader missing"); return null; }
        var mat = new Material(sh) { name = "A0a" };
        mat.SetTexture("_BaseMap", baseTex);
        mat.SetTexture("_BaseNormal", baseNrm);
        mat.SetTexture("_EdgeMap", edgeTex);
        mat.SetTexture("_EdgeNormal", edgeNrm);
        mat.SetTexture("_MossMap", mossTex);
        mat.SetTexture("_MossNormal", mossNrm);
        mat.SetTexture("_NoiseMap", noise);
        mat.SetFloat("_NoiseTiling", 6f);
        mat.SetFloat("_UseVertexMask", 1f);
        mat.SetFloat("_MaskThreshold", 0.02f);
        mat.SetFloat("_MaskContrast", 2.5f);
        mat.SetFloat("_EdgeAmount", 1f);
        mat.SetFloat("_MossAmount", 0.85f);
        mat.SetFloat("_MossUpBias", 0.35f);
        mat.SetVector("_MossDirection", new Vector4(0f, 1f, 0f, 0f));
        mat.SetFloat("_NormalStrength", 1f);
        mat.SetFloat("_AmbientBoost", 1f);
        mat.SetColor("_AmbientColor", new Color(0.45f, 0.47f, 0.52f));
        var old = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (old != null) AssetDatabase.DeleteAsset(MatPath);
        AssetDatabase.CreateAsset(mat, MatPath);
        return mat;
    }

    static void AssignMaterial(GameObject root, Material m)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = m;
            r.sharedMaterials = mats;
        }
    }

    static void Capture(GameObject root, Material mat)
    {
        var cam = Camera.main;
        if (cam == null) cam = Object.FindObjectOfType<Camera>();
        if (cam == null || mat == null) { Debug.LogError("[R45A0a] camera or material missing"); return; }
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../ArtSource/R45Evidence/A0a/v2"));
        Directory.CreateDirectory(outDir);

        var sun = Object.FindObjectOfType<Light>();
        if (sun != null)
        {
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            sun.shadows = LightShadows.Soft;
        }

        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.orthographic = true;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.60f, 0.66f);

        Vector3 coast = FindCoast(root);
        var bb = new Bounds(new Vector3(-6f, 7f, 0f), Vector3.one * 3f);
        var bungalow = root.transform.Find("bungalow");
        bool hasBb = false;
        if (bungalow != null)
        {
            foreach (var r in bungalow.GetComponentsInChildren<Renderer>())
            {
                if (!hasBb) { bb = r.bounds; hasBb = true; }
                else bb.Encapsulate(r.bounds);
            }
        }
        float bsize = Mathf.Max(bb.extents.x, Mathf.Max(bb.extents.y, bb.extents.z)) * 1.5f;
        Debug.Log("[R45A0a] bungalow center=" + bb.center + " extents=" + bb.extents + " size=" + bsize);

        var views = new[]
        {
            new View("island_full", new Vector3(0f, 0f, -50f), 12.5f, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }),
            new View("island_coast", new Vector3(coast.x, coast.y, -50f), 3.5f, new[] { 0, 2, 3, 4, 5, 7, 11 }),
            new View("bungalow", new Vector3(bb.center.x, bb.center.y, -50f), bsize, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }),
        };
        AssignMaterial(root, mat);
        foreach (var v in views)
        {
            cam.transform.position = v.pos;
            cam.orthographicSize = v.size;
            foreach (int d in v.dbg)
            {
                // Global switch avoids per-material property lag in edit-mode batch renders.
                Shader.SetGlobalFloat("_R45DebugView", d);
                cam.Render();
                Save(rt, Path.Combine(outDir, "a0a_" + v.name + "_dbg" + d + ".png"));
            }
        }

        cam.transform.position = new Vector3(bb.center.x, bb.center.y, -50f);
        cam.orthographicSize = bsize;
        Shader.SetGlobalFloat("_R45DebugView", 0);
        mat.SetFloat("_EdgeAmount", 0f);
        mat.SetFloat("_MossAmount", 0f);
        cam.Render();
        Save(rt, Path.Combine(outDir, "a0a_bungalow_layer_base.png"));
        mat.SetFloat("_EdgeAmount", 1f);
        cam.Render();
        Save(rt, Path.Combine(outDir, "a0a_bungalow_layer_edge.png"));
        mat.SetFloat("_MossAmount", 0.85f);
        cam.Render();
        Save(rt, Path.Combine(outDir, "a0a_bungalow_layer_moss.png"));
        mat.SetFloat("_BlendMode", 1f);
        cam.Render();
        Save(rt, Path.Combine(outDir, "a0a_bungalow_rnm_dbg0.png"));
        mat.SetFloat("_BlendMode", 0f);
        mat.SetFloat("_UseVertexMask", 0f);
        cam.Render();
        Save(rt, Path.Combine(outDir, "a0a_bungalow_novmask_dbg0.png"));
        mat.SetFloat("_UseVertexMask", 1f);
        Shader.SetGlobalFloat("_R45DebugView", 8);
        mat.SetFloat("_NormalStrength", 2.5f);
        cam.Render();
        Save(rt, Path.Combine(outDir, "a0a_bungalow_normal_whiteout.png"));
        mat.SetFloat("_BlendMode", 1f);
        cam.Render();
        Save(rt, Path.Combine(outDir, "a0a_bungalow_normal_rnm.png"));
        mat.SetFloat("_BlendMode", 0f);
        mat.SetFloat("_NormalStrength", 1f);
        Shader.SetGlobalFloat("_R45DebugView", 0);

        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);

        var p = new Params
        {
            curvatureScale = CurvatureScale,
            maskThreshold = 0.02f,
            maskContrast = 2.5f,
            note = "A0a v2: masks in UV2 (edge,cavity) and UV3 (ao), 2-hop 0.6 diffusion, dihedral hard edges; layer stack and dir debug 11; ambient via _AmbientColor.",
        };
        File.WriteAllText(Path.Combine(outDir, "params.json"), JsonUtility.ToJson(p, true));
        Debug.Log("[R45A0a] wrote " + outDir);
    }

    static Vector3 FindCoast(GameObject root)
    {
        var island = root.transform.Find("island_b2");
        if (island == null) return Vector3.zero;
        var mf = island.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return Vector3.zero;
        var m = mf.sharedMesh;
        var uv2 = m.uv2;
        if (uv2 == null || uv2.Length == 0) return Vector3.zero;
        int best = 0;
        float bv = -1f;
        for (int i = 0; i < uv2.Length; i++)
            if (uv2[i].x > bv) { bv = uv2[i].x; best = i; }
        var world = mf.transform.TransformPoint(m.vertices[best]);
        Debug.Log("[R45A0a] coast vertex edge=" + bv + " world=" + world);
        return world;
    }

    static void Save(RenderTexture rt, string path)
    {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = prev;
    }

    class View
    {
        public string name; public Vector3 pos; public float size; public int[] dbg;
        public View(string n, Vector3 p, float s, int[] d) { name = n; pos = p; size = s; dbg = d; }
    }

    [System.Serializable]
    class Params
    {
        public float curvatureScale;
        public float maskThreshold;
        public float maskContrast;
        public string note;
    }
}
