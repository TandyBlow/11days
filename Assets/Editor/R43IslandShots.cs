// R43 baseline capture: fixed camera/time/island variants for the HD comparison.
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class R43IslandShots
{
    public const string OutDir = "_simshots/r43";
    private static Sprite lastSprite;

    public static void HideHud()
    {
        var ui = Object.FindObjectOfType<UIManager>();
        if (ui != null) ui.HideInGameUI();
        var dawn = Object.FindObjectOfType<DawnFocusCard>();
        if (dawn != null) dawn.gameObject.SetActive(false);
    }

    public static void HideLife()
    {
        foreach (var go in Object.FindObjectsOfType<GameObject>())
        {
            if (go.transform.parent != null) continue;
            string n = go.name;
            if (n.StartsWith("Farmer") || n.StartsWith("Shopper") || n.StartsWith("Villager") ||
                n.StartsWith("Monster") || n.StartsWith("[HealthBar]") || n.StartsWith("EdgeFire"))
                go.SetActive(false);
        }
        string[] roots = { "[CloudShadows]", "[IslandAmbience]" };
        foreach (var n in roots)
        {
            var go = GameObject.Find(n);
            if (go != null) go.SetActive(false);
        }
    }

    public static void SetClock(float progress)
    {
        var gm = Object.FindObjectOfType<GameManager>();
        if (gm == null) return;
        gm.dayDuration = 100000f;
        var f = typeof(GameManager).GetField("dayTimer", BindingFlags.Instance | BindingFlags.NonPublic);
        if (f != null) f.SetValue(gm, 100000f * (1f - Mathf.Clamp01(progress)));
        DayLighting.ProgressOverride = -1f;
    }

    public static string Stage(bool town, float ortho, float x = 2.92f, float y = 0.69f, float progress = 0.25f)
    {
        HideHud();
        HideLife();
        SetClock(progress);
        var cam = Camera.main;
        var cc = cam.GetComponent<CameraController>();
        if (cc != null) cc.enabled = false;
        cam.transform.position = new Vector3(x, y, -10f);
        cam.orthographicSize = ortho;
        var bm = Object.FindObjectOfType<BuildManager>();
        if (bm != null)
        {
            var list = new List<BuildingSaveData>();
            if (town)
            {
                void Add(string name, int gx, int gy) => list.Add(new BuildingSaveData
                {
                    buildingName = name, gridX = gx, gridY = gy,
                    currentState = BuildingInstance.BuildingState.waiting, cropType = 1
                });
                int[] roadX = { 3, 5, 7, 9, 11, 13, 15, 17, 19, 21, 23, 25 };
                foreach (int rx in roadX) Add("Road_01", rx, 54);
                Add("Resident_01", 3, 40);
                Add("Resident_02", 9, 40);
                Add("Commercial_04", 49, 40);
                Add("Decoration_04", 55, 40);
                Add("Decoration_02", 29, 50);
            }
            bm.LoadBuildingsFromSave(list);
            if (town) bm.CompleteAllConstruction();
        }
        return $"stage town={town} ortho={ortho} cam={cam.transform.position} progress={progress}";
    }

    public static string SetIsland(string name)
    {
        var go = GameObject.Find("island_draw_1");
        if (go == null) return "MISSING island_draw_1";
        var sr = go.GetComponent<SpriteRenderer>();
        Texture2D tex = Resources.Load<Texture2D>("IslandHd/" + name);
        if (tex == null) return "MISSING IslandHd/" + name;
        float ppu = tex.width / 27.38f;
        if (lastSprite != null) Object.Destroy(lastSprite);
        lastSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f),
            ppu, 0, SpriteMeshType.FullRect);
        sr.sprite = lastSprite;
        return $"{name} {tex.width}x{tex.height} fmt={tex.format} mips={tex.mipmapCount} filter={tex.filterMode} ppu={ppu:F3}";
    }

    private static readonly System.Collections.Generic.List<Sprite> swapSprites = new System.Collections.Generic.List<Sprite>();

    public static string SetBuildingSprites(string prefix)
    {
        var map = new System.Collections.Generic.Dictionary<string, string>
        {
            { "平房", "bungalow" }, { "高脚屋", "hut" }, { "鱼店", "shop" }, { "瞭望塔", "tower" }
        };
        int swapped = 0;
        foreach (var bi in Object.FindObjectsOfType<BuildingInstance>())
        {
            var data = bi.GetBuildingData();
            if (data == null || !map.TryGetValue(data.buildingName, out var key)) continue;
            var tex = Resources.Load<Texture2D>("R43P3/" + prefix + "_" + key);
            if (tex == null) continue;
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.0025f),
                100f, 0, SpriteMeshType.FullRect);
            swapSprites.Add(sp);
            SpriteRenderer target = null;
            float best = 0f;
            foreach (var sr in bi.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.sprite == null) continue;
                float area = sr.sprite.rect.width * sr.sprite.rect.height
                             * sr.transform.lossyScale.x * sr.transform.lossyScale.y;
                if (area > best) { best = area; target = sr; }
            }
            if (target != null) { target.sprite = sp; swapped++; }
        }
        return $"swap {prefix} buildings={swapped}";
    }

    public static string DisableThreeDVisuals()
    {
        var driver = Object.FindObjectOfType<R41BuildingVisuals>();
        if (driver != null) driver.gameObject.SetActive(false);
        int detached = 0;
        foreach (var v in Object.FindObjectsOfType<R41ThreeDVisual>())
        {
            Transform child = v.transform.Find("R40_" + v.typeName);
            if (child != null) { Object.Destroy(child.gameObject); detached++; }
            if (v.sprite != null) v.sprite.enabled = true;
            foreach (Transform c in v.transform)
                if (c.name == "GroundPatch" || c.name == "EntranceApron" || c.name == "GroundShadow" || c.name == "ContactShadow")
                    c.gameObject.SetActive(true);
        }
        return $"detached 3D visuals={detached}";
    }

    public static string Capture(string name)
    {
        Directory.CreateDirectory(OutDir);
        string path = Path.GetFullPath(Path.Combine(OutDir, name + ".png"));
        ScreenCapture.CaptureScreenshot(path);
        return path;
    }

    public static string Snap(string name)
    {
        Directory.CreateDirectory(OutDir);
        string path = Path.GetFullPath(Path.Combine(OutDir, name + ".png"));
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.Destroy(tex);
        return path;
    }

    public static string RawCapture(string name)
    {
        Directory.CreateDirectory(OutDir);
        var cam = Camera.main;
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
        // same formula as UI/DayGradeMultiply: dst * lerp(1, color.rgb, color.a)
        var dcv = Object.FindObjectOfType<DayCycleVisual>();
        if (dcv != null)
        {
            var f = typeof(DayCycleVisual).GetField("gradeOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
            var img = f != null ? f.GetValue(dcv) as UnityEngine.UI.Image : null;
            if (img != null)
            {
                Color c = img.color;
                float rr = Mathf.Lerp(1f, c.r, c.a), gg = Mathf.Lerp(1f, c.g, c.a), bb = Mathf.Lerp(1f, c.b, c.a);
                var px = tex.GetPixels();
                for (int i = 0; i < px.Length; i++)
                {
                    px[i].r *= rr;
                    px[i].g *= gg;
                    px[i].b *= bb;
                }
                tex.SetPixels(px);
                tex.Apply();
            }
        }
        string path = Path.GetFullPath(Path.Combine(OutDir, name + ".png"));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.Destroy(tex);
        rt.Release();
        Object.Destroy(rt);
        return path;
    }

    private static readonly Dictionary<SpriteRenderer, Material> celRestore = new Dictionary<SpriteRenderer, Material>();
    private static Material defaultSpriteMat;

    public static string SetFx(bool cel, bool grade)
    {
        var gradeComp = Camera.main.GetComponent<Day1ColorGrade>();
        if (gradeComp != null) gradeComp.enabled = grade;
        var celMat = Day1CelSprite.Material;
        if (!cel && celMat != null)
        {
            if (defaultSpriteMat == null)
            {
                var tmp = new GameObject("R43Tmp");
                defaultSpriteMat = tmp.AddComponent<SpriteRenderer>().sharedMaterial;
                Object.Destroy(tmp);
            }
            foreach (var sr in Object.FindObjectsOfType<SpriteRenderer>())
                if (sr.sharedMaterial == celMat && !celRestore.ContainsKey(sr))
                {
                    celRestore[sr] = sr.sharedMaterial;
                    sr.sharedMaterial = defaultSpriteMat;
                }
        }
        else if (cel)
        {
            foreach (var kv in celRestore) if (kv.Key != null) kv.Key.sharedMaterial = kv.Value;
            celRestore.Clear();
        }
        return $"fx cel={cel} grade={grade} switched={celRestore.Count}";
    }

    public static string Configure(string name, bool mips, int filter, bool bc7)
    {
        string path = "Assets/Resources/IslandHd/" + name + ".png";
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return "missing " + path;
        ti.GetSourceTextureWidthAndHeight(out int w, out int h);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = w / 27.38f;
        ti.mipmapEnabled = mips;
        ti.filterMode = filter == 1 ? FilterMode.Bilinear : FilterMode.Trilinear;
        ti.anisoLevel = 1;
        ti.maxTextureSize = 8192;
        ti.textureCompression = bc7 ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        var ps = new TextureImporterPlatformSettings
        {
            name = "DefaultTexturePlatform", overridden = true, maxTextureSize = 8192,
            format = bc7 ? TextureImporterFormat.BC7 : TextureImporterFormat.Automatic,
            textureCompression = bc7 ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed,
            compressionQuality = 100,
        };
        ti.SetPlatformTextureSettings(ps);
        ti.SaveAndReimport();
        return $"{name} src={w}x{h} ppu={ti.spritePixelsPerUnit:F2} mips={mips} filter={filter} bc7={bc7}";
    }

    public static string FixImports()
    {
        var log = new System.Text.StringBuilder();
        log.AppendLine(Configure("island_A1_trilin_mip", true, 2, false));
        log.AppendLine(Configure("island_A1_trilin_nomip", false, 2, false));
        log.AppendLine(Configure("island_A1_bilin_mip", true, 1, false));
        log.AppendLine(Configure("island_A1_bilin_nomip", false, 1, false));
        log.AppendLine(Configure("island_A2_lanczos_2x", true, 2, false));
        log.AppendLine(Configure("island_A2_lanczos_2x_bc7", true, 2, true));
        log.AppendLine(Configure("island_A2_lanczos_8192", true, 2, false));
        log.AppendLine(Configure("island_A3_x4plus_2x", true, 2, false));
        log.AppendLine(Configure("island_A3_anime6b_2x", true, 2, false));
        return log.ToString();
    }

    public static string Dump()
    {
        var go = GameObject.Find("island_draw_1");
        var sr = go != null ? go.GetComponent<SpriteRenderer>() : null;
        var sp = sr != null ? sr.sprite : null;
        var tex = sp != null ? sp.texture : null;
        return tex == null
            ? "no island sprite"
            : $"{sp.name} tex={tex.width}x{tex.height} fmt={tex.format} mips={tex.mipmapCount} " +
              $"filter={tex.filterMode} ppu={sp.pixelsPerUnit} color={sr.color} order={sr.sortingOrder}";
    }
}
