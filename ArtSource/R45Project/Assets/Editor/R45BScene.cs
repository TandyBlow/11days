// R45 B: real 3D local plateau + coast scene, four painted buildings, trees, water.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class R45BScene
{
    const string Content = "Assets/R45/Content";
    const string Gen = Content + "/Generated";
    const string ScenePath = "Assets/R45/Scenes/R45Lab.unity";
    const float WaterY = 0f;
    const float SeabedY = -1.8f;
    const float PlateauH = 2.6f;
    const float RBase = 7.2f;
    const float Extent = 36f;
    const int GridN = 220;
    static float BeachMaxW = 3.8f;

    [MenuItem("R45/B Diag")]
    public static void Diag()
    {
        EditorSceneManager.OpenScene(ScenePath);
        foreach (var n in new[] { "bungalow", "hut", "shop", "tower" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Content + "/Buildings/" + n + ".fbx");
            if (prefab == null) { Debug.Log("[R45BDiag] missing " + n); continue; }
            var go = Object.Instantiate(prefab);
            go.name = n;
            go.transform.rotation = Quaternion.identity;
            var raw = MeshBounds(go);
            Debug.Log("[R45BDiag] " + n + " rawBounds size=" + raw.size + " center=" + raw.center);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var rb = r.bounds;
                Debug.Log("[R45BDiag]  renderer " + r.name + " " + r.GetType().Name + " boundsSize=" + rb.size +
                    " center=" + rb.center + " mats=" + r.sharedMaterials.Length + " localRot=" + r.transform.localEulerAngles +
                    " lossy=" + r.transform.lossyScale);
                foreach (var m in r.sharedMaterials)
                    if (m != null) Debug.Log("[R45BDiag]    mat " + m.name + " shader=" + (m.shader != null ? m.shader.name : "null") +
                        " tex=" + (m.mainTexture != null ? m.mainTexture.name : "none"));
            }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null)
                    Debug.Log("[R45BDiag]  mf " + mf.name + " verts=" + mf.sharedMesh.vertexCount + " subMeshes=" + mf.sharedMesh.subMeshCount +
                        " meshBounds=" + mf.sharedMesh.bounds.size);
            Object.DestroyImmediate(go);
        }
    }

    [MenuItem("R45/B Run")]
    public static void Run()
    {
        var ctx = Build();
        foreach (var t in new[] { "day", "dusk", "night" })
        {
            ApplyTime(ctx, t);
            Capture(ctx, t);
        }
        GroundDebug(ctx);
        WriteParams(ctx);
        Debug.Log("[R45B] done");
    }

    class Surf
    {
        public Renderer r;
        public int slot;
        public Material lit;
        public Material custom;
    }

    class Ctx
    {
        public GameObject root;
        public Camera cam;
        public Light sun;
        public RenderTexture rt;
        public List<Surf> slots = new List<Surf>();
        public string outDir;
    }

    static Ctx Build()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var old = GameObject.Find("[R45B]");
        if (old != null) Object.DestroyImmediate(old);
        var ctx = new Ctx();
        ctx.root = new GameObject("[R45B]");

        var ground = BuildGround(ctx);

        var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
        water.name = "Sea";
        water.transform.position = new Vector3(0f, WaterY, 0f);
        water.transform.localScale = new Vector3(30f, 1f, 30f);
        Object.DestroyImmediate(water.GetComponent<Collider>());
        water.transform.SetParent(ctx.root.transform, true);
        var wsh = Shader.Find("R45/IslandWater");
        if (wsh == null) { Debug.LogError("[R45B] water shader missing"); }
        else
        {
            var wm = new Material(wsh) { name = "BWater" };
            var foam = MakeNoiseGray("BWaterNoise");
            wm.SetTexture("_FoamTex", foam);
            wm.SetFloat("_WaterY", WaterY);
            wm.SetFloat("_SeabedY", SeabedY);
            wm.SetVector("_IslandCenter", new Vector4(0f, 0f, 0f, 0f));
            wm.SetFloat("_ShoreRadius", 7.5f);
            wm.SetFloat("_ShelfWidth", 5f);
            wm.SetFloat("_DepthRange", 0.9f);
            wm.SetFloat("_FoamDistance", 0.12f);
            wm.SetColor("_ShallowColor", new Color(0.30f, 0.60f, 0.62f));
            wm.SetColor("_DeepColor", new Color(0.07f, 0.24f, 0.40f));
            wm.SetFloat("_Alpha", 0.85f);
            wm.SetFloat("_WaveAmp", 0.05f);
            wm.SetFloat("_WaveScale", 1.4f);
            wm.SetFloat("_NoiseTiling", 0.5f);
            water.GetComponent<Renderer>().sharedMaterial = wm;
            water.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            water.GetComponent<Renderer>().receiveShadows = false;
        }

        PlaceBuildings(ctx);
        PlacePlants(ctx);

        var sun = Object.FindObjectOfType<Light>();
        if (sun == null)
        {
            var go = new GameObject("BSun");
            sun = go.AddComponent<Light>();
            go.transform.SetParent(ctx.root.transform, true);
        }
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        ctx.sun = sun;

        var cam = Camera.main;
        if (cam == null) cam = Object.FindObjectOfType<Camera>();
        if (cam == null)
        {
            var go = new GameObject("BCam");
            cam = go.AddComponent<Camera>();
            go.transform.SetParent(ctx.root.transform, true);
        }
        ctx.cam = cam;
        cam.orthographic = true;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 300f;
        cam.transform.rotation = Quaternion.Euler(30f, 45f, 0f);
        var target = new Vector3(0f, 2.0f, 0.5f);
        cam.transform.position = target - cam.transform.forward * 32f;
        cam.orthographicSize = 6.2f;

        ctx.rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = ctx.rt;
        ctx.outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../ArtSource/R45Evidence/B"));
        Directory.CreateDirectory(ctx.outDir);
        return ctx;
    }

    // ---------- terrain ----------

    static float BeachWeight(float a)
    {
        float d = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, -135f)) * Mathf.Deg2Rad;
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.15f, d));
    }

    static float CoastR(float a)
    {
        return RBase + 0.9f * Mathf.Sin(3f * a + 1.2f) + 0.5f * Mathf.Sin(7f * a + 0.4f) + 0.3f * Mathf.Sin(11f * a + 2.1f);
    }

    static float Terrain(float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        float a = Mathf.Atan2(z, x);
        float R = CoastR(a);
        float bw = BeachWeight(a);
        float Rp = R - Mathf.Lerp(1.5f, BeachMaxW, bw);
        float n1 = Mathf.PerlinNoise(x * 0.35f + 13.1f, z * 0.35f + 7.7f) - 0.5f;
        float n2 = Mathf.PerlinNoise(x * 1.3f + 3.3f, z * 1.3f + 9.2f) - 0.5f;
        float top = PlateauH + n1 * 0.5f + n2 * 0.18f;
        if (r <= Rp) return top;
        if (r <= R)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Rp, R, r));
            float bottom = Mathf.Lerp(-0.5f, 0.08f, bw);
            float y = Mathf.Lerp(top, bottom, t);
            if (bw < 0.5f)
                y += (0.5f - bw) * (Mathf.PerlinNoise(a * 2.6f + 1.3f, y * 1.9f + 4.1f) - 0.5f) * 0.55f;
            return y;
        }
        float bottomB = Mathf.Lerp(-0.5f, 0.08f, bw);
        return Mathf.Lerp(bottomB, SeabedY, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(R, R + 6f, r)));
    }

    static Renderer BuildGround(Ctx ctx)
    {
        int side = GridN + 1;
        var verts = new Vector3[side * side];
        var uvs = new Vector2[side * side];
        for (int iz = 0; iz < side; iz++)
        {
            for (int ix = 0; ix < side; ix++)
            {
                float x = -Extent * 0.5f + Extent * ix / GridN;
                float z = -Extent * 0.5f + Extent * iz / GridN;
                int i = iz * side + ix;
                verts[i] = new Vector3(x, Terrain(x, z), z);
                uvs[i] = new Vector2(x / 16f + 0.5f, z / 16f + 0.5f);
            }
        }
        var grass = new List<int>();
        var rock = new List<int>();
        var sand = new List<int>();
        for (int iz = 0; iz < GridN; iz++)
        {
            for (int ix = 0; ix < GridN; ix++)
            {
                int a = iz * side + ix;
                int b = a + 1;
                int c = a + side;
                int d = c + 1;
                AddTri(verts, a, c, b, grass, rock, sand);
                AddTri(verts, b, c, d, grass, rock, sand);
            }
        }
        var mesh = new Mesh { name = "BGround" };
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.subMeshCount = 3;
        mesh.SetTriangles(grass, 0);
        mesh.SetTriangles(rock, 1);
        mesh.SetTriangles(sand, 2);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();

        var go = new GameObject("Ground");
        go.transform.SetParent(ctx.root.transform, true);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        var grassMat = MakeLit("BGrass", MakeNoiseColor("BGrassTex", new Color(0.40f, 0.47f, 0.24f), 0.14f), Color.white, 0.05f);
        var rockMat = MakeLit("BRock", MakeNoiseColor("BRockTex", new Color(0.66f, 0.55f, 0.44f), 0.18f), Color.white, 0.08f);
        var sandMat = MakeLit("BSand", MakeNoiseColor("BSandTex", new Color(0.68f, 0.62f, 0.47f), 0.12f), Color.white, 0.10f);
        mr.sharedMaterials = new[] { grassMat, rockMat, sandMat };
        for (int i = 0; i < 3; i++)
            ctx.slots.Add(new Surf
            {
                r = mr,
                slot = i,
                lit = mr.sharedMaterials[i],
                custom = MakeCustom("B" + i, mr.sharedMaterials[i].GetTexture("_BaseMap"), Color.white, false)
            });
        return mr;
    }

    static void AddTri(Vector3[] v, int a, int b, int c, List<int> grass, List<int> rock, List<int> sand)
    {
        var ab = v[b] - v[a];
        var ac = v[c] - v[a];
        var n = Vector3.Cross(ab, ac).normalized;
        if (n.y < 0f) { int t = b; b = c; c = t; n = -n; }
        float ym = (v[a].y + v[b].y + v[c].y) / 3f;
        float cx = (v[a].x + v[b].x + v[c].x) / 3f;
        float cz = (v[a].z + v[b].z + v[c].z) / 3f;
        float bw = BeachWeight(Mathf.Atan2(cz, cx));
        List<int> dst;
        if (ym < 0.5f) dst = sand;
        else if (bw > 0.5f && n.y > 0.4f) dst = sand;
        else if (n.y > 0.62f) dst = grass;
        else dst = rock;
        dst.Add(a); dst.Add(b); dst.Add(c);
    }

    // ---------- props ----------

    static void PlaceBuildings(Ctx ctx)
    {
        var defs = new[]
        {
            new BuildDef("bungalow", new Vector2(0.8f, 0.6f), 0.70f),
            new BuildDef("hut", new Vector2(-1.7f, 1.5f), 0.80f),
            new BuildDef("shop", new Vector2(2.1f, 1.6f), 0.78f),
            new BuildDef("tower", new Vector2(3.1f, 3.2f), 1.10f),
        };
        foreach (var d in defs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Content + "/Buildings/Merged/" + d.name + "_merged.prefab");
            if (prefab == null) { Debug.LogError("[R45B] missing merged " + d.name); continue; }
            var go = Object.Instantiate(prefab, ctx.root.transform);
            go.name = d.name;
            go.transform.rotation = Quaternion.identity;
            var raw = MeshBounds(go);
            float bscale = d.height / Mathf.Max(raw.size.y, 1e-3f);
            go.transform.localScale = Vector3.one * bscale;
            var b = MeshBounds(go);
            go.transform.position = new Vector3(d.pos.x, Terrain(d.pos.x, d.pos.y) - b.min.y, d.pos.y);

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Content + "/Buildings/" + d.name + "_paint.png");
            var paint = MakeLit(d.name + "Paint", tex, Color.white, 0.05f);
            var glass = MakeLit(d.name + "Glass", null, new Color(0.22f, 0.30f, 0.38f), 0.92f);
            var paintC = MakeCustom(d.name + "PaintC", tex, Color.white, false);
            var glassC = MakeCustom(d.name + "GlassC", null, new Color(0.22f, 0.30f, 0.38f), false);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string mn = ms[i] != null ? ms[i].name.ToLowerInvariant() : "";
                    bool isGlass = mn.Contains("glass");
                    var lit = isGlass ? glass : paint;
                    var cus = isGlass ? glassC : paintC;
                    ms[i] = lit;
                    ctx.slots.Add(new Surf { r = r, slot = i, lit = lit, custom = cus });
                }
                r.sharedMaterials = ms;
            }
            Debug.Log("[R45B] building " + d.name + " base=" + (Terrain(d.pos.x, d.pos.y)).ToString("F2") + " size=" + b.size + " scale=" + bscale.ToString("F2"));
        }
    }

    static void PlacePlants(Ctx ctx)
    {
        var defs = new[]
        {
            new PlantDef("NormalTree_1", "NormalTree_Bark_1k", "NormalTree_Leaves", 1.45f, new Vector2(-4.6f, -0.6f)),
            new PlantDef("NormalTree_2", "NormalTree_Bark_1k", "NormalTree_Leaves", 1.35f, new Vector2(-3.9f, 3.0f)),
            new PlantDef("NormalTree_3", "NormalTree_Bark_1k", "NormalTree_Leaves", 1.60f, new Vector2(-0.4f, 4.8f)),
            new PlantDef("BirchTree_1", "BirchTree_Bark_1k", "BirchTree_Leaves", 1.55f, new Vector2(4.2f, 4.4f)),
            new PlantDef("MapleTree_1", "MapleTree_Bark_1k", "MapleTree_Leaves", 1.30f, new Vector2(5.2f, 1.4f)),
            new PlantDef("Bush_Large", "NormalTree_Leaves", "NormalTree_Leaves", 0.55f, new Vector2(1.4f, -1.9f)),
        };
        foreach (var d in defs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Content + "/Trees/" + d.name + ".fbx");
            if (prefab == null) { Debug.LogError("[R45B] missing " + d.name); continue; }
            var go = Object.Instantiate(prefab, ctx.root.transform);
            go.name = d.name;
            go.transform.rotation = Quaternion.identity;
            var b = MeshBounds(go);
            float scale = d.height / Mathf.Max(b.size.y, 1e-3f);
            go.transform.localScale = Vector3.one * scale;
            b = MeshBounds(go);
            go.transform.position = new Vector3(d.pos.x, Terrain(d.pos.x, d.pos.y) - b.min.y, d.pos.y);

            var barkTex = d.bark != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(Content + "/Trees/" + d.bark + ".png") : null;
            var leafTex = d.leaf != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(Content + "/Trees/" + d.leaf + ".png") : null;
            var bark = MakeLit(d.name + "Bark", barkTex, Color.white, 0.1f);
            var leaves = MakeLit(d.name + "Leaves", leafTex, Color.white, 0.05f, d.leaf != null);
            var barkC = MakeCustom(d.name + "BarkC", barkTex, Color.white, false);
            var leafC = MakeCustom(d.name + "LeavesC", leafTex, Color.white, d.leaf != null);
            bool forceLeaf = d.name == "Bush_Large";
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string mn = ms[i] != null ? ms[i].name.ToLowerInvariant() : "";
                    bool isLeaf = forceLeaf || mn.Contains("leaf") || mn.Contains("leaves");
                    var lit = isLeaf ? leaves : bark;
                    var cus = isLeaf ? leafC : barkC;
                    ms[i] = lit;
                    ctx.slots.Add(new Surf { r = r, slot = i, lit = lit, custom = cus });
                }
                r.sharedMaterials = ms;
            }
        }
        var rock = AssetDatabase.LoadAssetAtPath<GameObject>(Content + "/Trees/Rock_1.fbx");
        if (rock != null)
        {
            foreach (var p in new[] { new Vector2(5.6f, 2.2f), new Vector2(-5.4f, 4.2f), new Vector2(4.0f, -2.6f) })
            {
                var go = Object.Instantiate(rock, ctx.root.transform);
                go.name = "Rock";
                go.transform.rotation = Quaternion.Euler(0f, 37f * p.x, 0f);
                var b = MeshBounds(go);
                float scale = 0.55f / Mathf.Max(b.size.y, 1e-3f);
                go.transform.localScale = Vector3.one * scale;
                b = MeshBounds(go);
                go.transform.position = new Vector3(p.x, Terrain(p.x, p.y) - b.min.y - 0.12f * b.size.y, p.y);
                var mat = MakeLit("BRockProp", MakeNoiseColor("BRockPropTex", new Color(0.66f, 0.62f, 0.55f), 0.2f), Color.white, 0.08f);
                var cus = MakeCustom("BRockPropC", mat.GetTexture("_BaseMap"), Color.white, false);
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var ms = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < ms.Length; i++) ms[i] = mat;
                    r.sharedMaterials = ms;
                    for (int i = 0; i < ms.Length; i++)
                        ctx.slots.Add(new Surf { r = r, slot = i, lit = mat, custom = cus });
                }
            }
        }
    }

    // ---------- lighting / capture ----------

    static void GroundDebug(Ctx ctx)
    {
        var cols = new[] { new Color(0.1f, 0.8f, 0.1f), new Color(0.8f, 0.1f, 0.1f), new Color(0.1f, 0.2f, 0.9f) };
        var mats = new Material[3];
        for (int i = 0; i < 3; i++)
        {
            mats[i] = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Dbg" + i };
            mats[i].SetColor("_BaseColor", cols[i]);
        }
        var g = ctx.root.transform.Find("Ground");
        if (g == null) return;
        var mr = g.GetComponent<Renderer>();
        var orig = mr.sharedMaterials;
        mr.sharedMaterials = mats;
        Shoot(ctx, "b_debug_ground");
        mr.sharedMaterials = orig;
    }

    [MenuItem("R45/B Variants")]
    public static void Variants()
    {
        var ctx = Build();
        ApplyTime(ctx, "day");
        var g = ctx.root.transform.Find("Ground");
        if (g == null) { Debug.LogError("[R45B] no ground"); return; }
        var mr = g.GetComponent<Renderer>();
        var mats = mr.sharedMaterials;
        var tgt = new Vector3(-1.8f, PlateauH + 0.1f, 3.0f);

        SetVariantCam(ctx, tgt, 1.2f);
        Shoot(ctx, "b_norm_mesh");

        SetBump(mats, MakeTerrainNormal(), 1f);
        Shoot(ctx, "b_norm_baked");

        SetBump(mats, MakeDetailNormal(), 1.2f);
        Shoot(ctx, "b_norm_detail");
        ClearBump(mats);

        var islandTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Content + "/Island/island_color.png");
        SetBase(mats, islandTex, Vector4.one);
        Shoot(ctx, "b_surf_existing");

        SetBase(mats, MakeLocalGround(), Vector4.one);
        Shoot(ctx, "b_surf_local");

        var layered = AssetDatabase.LoadAssetAtPath<Material>("Assets/R45/Materials/A0a.mat");
        if (layered != null)
        {
            BakeGroundMasks(g.GetComponent<MeshFilter>().sharedMesh);
            var arr = new Material[mats.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = layered;
            mr.sharedMaterials = arr;
            Shoot(ctx, "b_surf_layered");
            mr.sharedMaterials = mats;
        }
        else Debug.LogError("[R45B] A0a material missing");

        RestoreCam(ctx);
        Debug.Log("[R45B] variants done");
    }

    [MenuItem("R45/B Review")]
    public static void Review()
    {
        var ctx = Build();
        ApplyTime(ctx, "day");
        var g = ctx.root.transform.Find("Ground");
        if (g == null) { Debug.LogError("[R45B] no ground"); return; }
        var mr = g.GetComponent<Renderer>();
        var mats = mr.sharedMaterials;
        var full = new Vector3(0f, 2.0f, 0.5f);

        SetVariantCam(ctx, full, 6.2f);
        var islandTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Content + "/Island/island_color.png");
        SetBase(mats, islandTex, Vector4.one);
        Shoot(ctx, "b_surf_existing_full");
        SetBase(mats, MakeLocalGround(), Vector4.one);
        Shoot(ctx, "b_surf_local_full");
        var layered = AssetDatabase.LoadAssetAtPath<Material>("Assets/R45/Materials/A0a.mat");
        if (layered != null)
        {
            BakeGroundMasks(g.GetComponent<MeshFilter>().sharedMesh);
            var arr = new Material[mats.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = layered;
            mr.sharedMaterials = arr;
            Shoot(ctx, "b_surf_layered_full");
        }
        Cleanup(ctx);

        ctx = Build();
        ApplyTime(ctx, "day");
        g = ctx.root.transform.Find("Ground");
        mr = g.GetComponent<Renderer>();
        mats = mr.sharedMaterials;
        SetVariantCam(ctx, new Vector3(-6.4f, 1.1f, -1.6f), 2.0f);
        Shoot(ctx, "b_norm_rock_mesh");
        SetBump(mats, MakeTerrainNormal(), 1f);
        Shoot(ctx, "b_norm_rock_baked");
        SetBump(mats, MakeDetailNormal(), 1.2f);
        Shoot(ctx, "b_norm_rock_detail");
        Cleanup(ctx);

        BeachMaxW = 3.8f;
        ctx = Build(); ApplyTime(ctx, "day");
        Shoot(ctx, "b_beach_wide_full");
        Cleanup(ctx);
        BeachMaxW = 2.2f;
        ctx = Build(); ApplyTime(ctx, "day");
        Shoot(ctx, "b_beach_narrow_full");
        Cleanup(ctx);
        BeachMaxW = 3.8f;

        ctx = Build();
        ApplyTime(ctx, "day");
        string zoomDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../ReviewFrames/zoom"));
        Directory.CreateDirectory(zoomDir);
        var zoomTarget = new Vector3(0.7f, PlateauH + 0.4f, 1.4f);
        for (int i = 0; i < 60; i++)
        {
            float t = Mathf.SmoothStep(0f, 1f, i / 59f);
            SetVariantCam(ctx, zoomTarget, Mathf.Lerp(8.0f, 2.0f, t));
            SaveFrame(ctx, zoomDir, i);
        }
        Cleanup(ctx);

        ctx = Build();
        string cycDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../ReviewFrames/daycycle"));
        Directory.CreateDirectory(cycDir);
        SetVariantCam(ctx, new Vector3(0f, 2.0f, 0.5f), 6.2f);
        var day = new LightKey(new Vector3(48f, 22f, 0f), new Color(1f, 0.96f, 0.88f), 0.8f, new Color(0.38f, 0.42f, 0.48f));
        var dusk = new LightKey(new Vector3(14f, -62f, 0f), new Color(1f, 0.58f, 0.38f), 0.7f, new Color(0.28f, 0.24f, 0.28f));
        var night = new LightKey(new Vector3(40f, 25f, 0f), new Color(0.42f, 0.52f, 0.85f), 0.25f, new Color(0.10f, 0.12f, 0.17f));
        for (int i = 0; i < 72; i++)
        {
            float t = i / 71f;
            var k = t < 0.5f ? LightKey.Lerp(day, dusk, t * 2f) : LightKey.Lerp(dusk, night, (t - 0.5f) * 2f);
            ApplyLight(ctx, k);
            SaveFrame(ctx, cycDir, i);
        }
        Cleanup(ctx);
        Debug.Log("[R45B] review done");
    }

    static void SaveFrame(Ctx ctx, string dir, int i)
    {
        Shader.SetGlobalFloat("_R45DebugView", 0);
        ctx.cam.ResetProjectionMatrix();
        ctx.cam.Render();
        ctx.cam.Render();
        GL.Flush();
        Save(ctx.rt, Path.Combine(dir, "f_" + i.ToString("000") + ".png"));
    }

    static void ApplyLight(Ctx ctx, LightKey k)
    {
        ctx.sun.transform.rotation = Quaternion.Euler(k.euler);
        ctx.sun.color = k.color;
        ctx.sun.intensity = k.intensity;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = k.ambient;
        var probe = new SphericalHarmonicsL2();
        probe.AddAmbientLight(k.ambient);
        RenderSettings.ambientProbe = probe;
    }

    static void Cleanup(Ctx ctx)
    {
        if (ctx == null) return;
        if (ctx.cam != null) ctx.cam.targetTexture = null;
        if (ctx.rt != null) { ctx.rt.Release(); Object.DestroyImmediate(ctx.rt); }
        if (ctx.root != null) Object.DestroyImmediate(ctx.root);
    }

    class LightKey
    {
        public Vector3 euler; public Color color; public float intensity; public Color ambient;
        public LightKey(Vector3 e, Color c, float i, Color a) { euler = e; color = c; intensity = i; ambient = a; }
        public static LightKey Lerp(LightKey a, LightKey b, float t)
        {
            return new LightKey(Vector3.Lerp(a.euler, b.euler, t), Color.Lerp(a.color, b.color, t),
                Mathf.Lerp(a.intensity, b.intensity, t), Color.Lerp(a.ambient, b.ambient, t));
        }
    }

    static void SetVariantCam(Ctx ctx, Vector3 target, float size)
    {
        ctx.cam.orthographicSize = size;
        ctx.cam.transform.position = target - ctx.cam.transform.forward * 32f;
    }

    static void RestoreCam(Ctx ctx)
    {
        var back = new Vector3(0f, 2.0f, 0.5f);
        ctx.cam.transform.position = back - ctx.cam.transform.forward * 32f;
        ctx.cam.orthographicSize = 6.2f;
    }

    static void SetBump(Material[] mats, Texture2D tex, float scale)
    {
        foreach (var m in mats)
        {
            m.SetTexture("_BumpMap", tex);
            m.SetFloat("_BumpScale", scale);
            m.EnableKeyword("_NORMALMAP");
        }
    }

    static void ClearBump(Material[] mats)
    {
        foreach (var m in mats) m.DisableKeyword("_NORMALMAP");
    }

    static void SetBase(Material[] mats, Texture2D tex, Vector4 st)
    {
        if (tex == null) return;
        foreach (var m in mats)
        {
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", new Vector2(st.x, st.y));
            m.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w));
        }
    }

    static float DetailH(float x, float z)
    {
        return 0.10f * (Mathf.PerlinNoise(x * 2.7f + 5f, z * 2.7f + 9f) - 0.5f)
             + 0.05f * (Mathf.PerlinNoise(x * 7.9f + 1f, z * 7.9f + 3f) - 0.5f);
    }

    static Texture2D MakeTerrainNormal()
    {
        string path = Gen + "/BTerrainNormal.asset";
        var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (old != null) return old;
        const int s = 1024;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true, true) { name = "BTerrainNormal" };
        tex.wrapMode = TextureWrapMode.Clamp;
        float e = 16f / s;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float wx = -8f + 16f * (x + 0.5f) / s;
                float wz = -8f + 16f * (y + 0.5f) / s;
                float h = DetailH(wx, wz);
                float hx = DetailH(wx + e, wz);
                float hz = DetailH(wx, wz + e);
                var n = new Vector3(-(hx - h) / e, -(hz - h) / e, 1f).normalized;
                tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
            }
        tex.Apply();
        AssetDatabase.CreateAsset(tex, path);
        AssetDatabase.SaveAssets();
        return tex;
    }

    static Texture2D MakeDetailNormal()
    {
        string path = Gen + "/BDetailNormal.asset";
        var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (old != null) return old;
        const int s = 512;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true, true) { name = "BDetailNormal" };
        tex.wrapMode = TextureWrapMode.Repeat;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float h = Mathf.PerlinNoise(x * 0.05f + 3.7f, y * 0.05f + 8.1f);
                float hx = Mathf.PerlinNoise((x + 1) * 0.05f + 3.7f, y * 0.05f + 8.1f);
                float hy = Mathf.PerlinNoise(x * 0.05f + 3.7f, (y + 1) * 0.05f + 8.1f);
                var n = new Vector3(-(hx - h) * 24f, -(hy - h) * 24f, 1f).normalized;
                tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
            }
        tex.Apply();
        AssetDatabase.CreateAsset(tex, path);
        AssetDatabase.SaveAssets();
        return tex;
    }

    static Texture2D MakeLocalGround()
    {
        string path = Gen + "/BLocalGround.asset";
        var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (old != null) return old;
        const int s = 1024;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true, false) { name = "BLocalGround" };
        tex.wrapMode = TextureWrapMode.Clamp;
        var grass = new Color(0.40f, 0.47f, 0.24f);
        var rock = new Color(0.66f, 0.55f, 0.44f);
        var sand = new Color(0.68f, 0.62f, 0.47f);
        float e = 16f / s;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float wx = -8f + 16f * (x + 0.5f) / s;
                float wz = -8f + 16f * (y + 0.5f) / s;
                float h = Terrain(wx, wz);
                float hx = Terrain(wx + e, wz);
                float hz = Terrain(wx, wz + e);
                float slope = Mathf.Sqrt((hx - h) * (hx - h) + (hz - h) * (hz - h)) / e;
                float bw = BeachWeight(Mathf.Atan2(wz, wx));
                Color c;
                if (h < 0.5f || (bw > 0.5f && h < PlateauH - 0.4f)) c = sand;
                else if (slope > 0.8f) c = rock;
                else c = grass;
                float n = Mathf.PerlinNoise(wx * 0.9f + 2.1f, wz * 0.9f + 6.3f);
                float f = 1f + (n - 0.5f) * 0.22f;
                tex.SetPixel(x, y, new Color(c.r * f, c.g * f, c.b * f, 1f));
            }
        tex.Apply();
        AssetDatabase.CreateAsset(tex, path);
        AssetDatabase.SaveAssets();
        return tex;
    }

    static void BakeGroundMasks(Mesh mesh)
    {
        if (mesh == null || !mesh.isReadable) return;
        var verts = mesh.vertices;
        var normals = mesh.normals;
        var tris = mesh.triangles;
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
        for (int i = 0; i < verts.Length; i++)
        {
            float sum = 0f; int n = 0;
            foreach (int j in adj[i])
            {
                var d = verts[j] - verts[i];
                if (d.sqrMagnitude > 1e-10f) { sum += Vector3.Dot(normals[i], d.normalized); n++; }
            }
            float curv = n > 0 ? sum / n : 0f;
            edge[i] = Mathf.Clamp01(-curv * 20f);
            cavity[i] = Mathf.Clamp01(curv * 20f);
        }
        for (int pass = 0; pass < 2; pass++)
        {
            var e2 = (float[])edge.Clone();
            var c2 = (float[])cavity.Clone();
            for (int i = 0; i < verts.Length; i++)
                foreach (int j in adj[i])
                {
                    if (edge[j] * 0.6f > e2[i]) e2[i] = edge[j] * 0.6f;
                    if (cavity[j] * 0.6f > c2[i]) c2[i] = cavity[j] * 0.6f;
                }
            edge = e2; cavity = c2;
        }
        var uv2 = new Vector2[verts.Length];
        var uv3 = new Vector2[verts.Length];
        var cols = new Color32[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            uv2[i] = new Vector2(edge[i], cavity[i]);
            uv3[i] = new Vector2(1f, 1f);
            cols[i] = new Color32((byte)(edge[i] * 255f), (byte)(cavity[i] * 255f), 255, 255);
        }
        mesh.uv2 = uv2;
        mesh.uv3 = uv3;
        mesh.colors32 = cols;
        mesh.RecalculateTangents();
    }

    static void ApplyTime(Ctx ctx, string t)
    {
        Color amb;
        switch (t)
        {
            case "dusk":
                ctx.sun.color = new Color(1f, 0.58f, 0.38f);
                ctx.sun.intensity = 0.7f;
                ctx.sun.transform.rotation = Quaternion.Euler(14f, -62f, 0f);
                amb = new Color(0.28f, 0.24f, 0.28f);
                break;
            case "night":
                ctx.sun.color = new Color(0.42f, 0.52f, 0.85f);
                ctx.sun.intensity = 0.25f;
                ctx.sun.transform.rotation = Quaternion.Euler(40f, 25f, 0f);
                amb = new Color(0.10f, 0.12f, 0.17f);
                break;
            default:
                ctx.sun.color = new Color(1f, 0.96f, 0.88f);
                ctx.sun.intensity = 0.8f;
                ctx.sun.transform.rotation = Quaternion.Euler(48f, 22f, 0f);
                amb = new Color(0.38f, 0.42f, 0.48f);
                break;
        }
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = amb;
        var probe = new SphericalHarmonicsL2();
        probe.AddAmbientLight(amb);
        RenderSettings.ambientProbe = probe;
    }

    static void Capture(Ctx ctx, string time)
    {
        ApplySlots(ctx, false);
        Shoot(ctx, "b_" + time + "_lit_full");
        Close(ctx, "b_" + time + "_lit_close");

        ApplySlots(ctx, true);
        Shoot(ctx, "b_" + time + "_custom_full");
        Close(ctx, "b_" + time + "_custom_close");

        ApplySlots(ctx, false);
    }

    static void ApplySlots(Ctx ctx, bool custom)
    {
        foreach (var s in ctx.slots)
        {
            var ms = s.r.sharedMaterials;
            if (s.slot >= ms.Length) continue;
            ms[s.slot] = custom ? s.custom : s.lit;
            s.r.sharedMaterials = ms;
        }
    }

    static void Shoot(Ctx ctx, string name)
    {
        Shader.SetGlobalFloat("_R45DebugView", 0);
        ctx.cam.ResetProjectionMatrix();
        ctx.cam.Render();
        ctx.cam.Render();
        GL.Flush();
        Debug.Log("[R45B] shot " + name + " pos=" + ctx.cam.transform.position.ToString("F2") + " size=" + ctx.cam.orthographicSize.ToString("F2") + " ortho=" + ctx.cam.orthographic);
        Save(ctx.rt, Path.Combine(ctx.outDir, name + ".png"));
    }

    static void Close(Ctx ctx, string name)
    {
        ctx.cam.orthographicSize = 2.1f;
        var target = new Vector3(0.7f, PlateauH + 0.45f, 1.5f);
        ctx.cam.transform.position = target - ctx.cam.transform.forward * 32f;
        Shoot(ctx, name);
        var back = new Vector3(0f, 2.0f, 0.5f);
        ctx.cam.transform.position = back - ctx.cam.transform.forward * 32f;
        ctx.cam.orthographicSize = 6.2f;
    }

    static void Save(RenderTexture rt, string path)
    {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Flush();
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = prev;
    }

    // ---------- helpers ----------

    static Material MakeLit(string name, Texture2D tex, Color tint, float smooth, bool alphaClip = false)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        if (alphaClip)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = 2450;
        }
        return m;
    }

    static Material MakeCustom(string name, Texture tex, Color tint, bool alphaClip)
    {
        var sh = Shader.Find("R45/CyaniluxLit");
        if (sh == null) return null;
        var m = new Material(sh) { name = name };
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_BandLow", 0.2f);
        m.SetFloat("_BandHigh", 0.45f);
        m.SetFloat("_ShadowFloor", 0.35f);
        m.SetFloat("_AmbientBoost", 1f);
        m.SetColor("_RimColor", new Color(0.9f, 0.82f, 0.62f));
        m.SetFloat("_RimPower", 3f);
        if (alphaClip)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = 2450;
        }
        return m;
    }

    static Texture2D MakeNoiseColor(string name, Color tint, float amount)
    {
        string path = Gen + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (old != null) return old;
        Directory.CreateDirectory(Gen);
        var tex = new Texture2D(512, 512, TextureFormat.RGBA32, true, false) { name = name };
        tex.wrapMode = TextureWrapMode.Repeat;
        for (int y = 0; y < 512; y++)
            for (int x = 0; x < 512; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.06f + 3.1f, y * 0.06f + 7.7f);
                float g = Mathf.PerlinNoise(x * 0.28f + 21.3f, y * 0.28f + 2.9f);
                float f = 1f + (n - 0.5f) * amount * 2f + (g - 0.5f) * amount * 0.6f;
                tex.SetPixel(x, y, new Color(tint.r * f, tint.g * f, tint.b * f, 1f));
            }
        tex.Apply();
        AssetDatabase.CreateAsset(tex, path);
        AssetDatabase.SaveAssets();
        return tex;
    }

    static Texture2D MakeNoiseGray(string name)
    {
        string path = Gen + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (old != null) return old;
        Directory.CreateDirectory(Gen);
        var tex = new Texture2D(256, 256, TextureFormat.RGBA32, true, true) { name = name };
        tex.wrapMode = TextureWrapMode.Repeat;
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.07f + 11.2f, y * 0.07f + 5.3f);
                tex.SetPixel(x, y, new Color(n, n, n, 1f));
            }
        tex.Apply();
        AssetDatabase.CreateAsset(tex, path);
        AssetDatabase.SaveAssets();
        return tex;
    }

    static Bounds MeshBounds(GameObject go)
    {
        Bounds b = default;
        bool any = false;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = mf.sharedMesh;
            if (mesh == null) continue;
            var m = mf.transform.localToWorldMatrix;
            foreach (var v in mesh.vertices)
            {
                var p = m.MultiplyPoint3x4(v);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return any ? b : new Bounds(go.transform.position, Vector3.zero);
    }

    static void WriteParams(Ctx ctx)
    {
        var p = new Params
        {
            plateauHeight = PlateauH,
            coastRadius = RBase,
            grid = GridN,
            terrainExtent = Extent,
            waterY = WaterY,
            seabedY = SeabedY,
            cameraEuler = "30,45,0",
            orthoFull = 6.2f,
            orthoClose = 2.1f,
            sunDay = "48,22,0.8", sunDusk = "14,-62,0.7", sunNight = "40,25,0.25",
            note = "B local plateau: radial heightfield, grass/rock/sand submeshes, island ring water, building heights 0.70-1.10, trees 1.30-1.60.",
        };
        File.WriteAllText(Path.Combine(ctx.outDir, "params.json"), JsonUtility.ToJson(p, true));
    }

    class BuildDef
    {
        public string name; public Vector2 pos; public float height;
        public BuildDef(string n, Vector2 p, float h) { name = n; pos = p; height = h; }
    }

    class PlantDef
    {
        public string name, bark, leaf; public float height; public Vector2 pos;
        public PlantDef(string n, string b, string l, float h, Vector2 p) { name = n; bark = b; leaf = l; height = h; pos = p; }
    }

    [System.Serializable]
    class Params
    {
        public float plateauHeight, coastRadius, waterY, seabedY, orthoFull, orthoClose;
        public int grid;
        public float terrainExtent;
        public string cameraEuler, sunDay, sunDusk, sunNight, note;
    }
}
