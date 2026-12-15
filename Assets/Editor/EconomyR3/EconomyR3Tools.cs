using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using EconomyR3;

// Generates R3 data assets: real terrain map, 32 BuildingData entries, BuildingDatabaseR3 and
// clearly-marked temporary placeholder prefabs (Assets/Prefabs/EconomyR3/Placeholder).
public static class EconomyR3Tools
{
    public const string DataDir = "Assets/Data/EconomyR3";
    public const string ResDir = "Assets/Resources/EconomyR3";
    public const string PlaceholderDir = "Assets/Prefabs/EconomyR3/Placeholder";
    public const string PlaceholderArtDir = PlaceholderDir + "/Art";
    public const string TownArtDir = "Assets/Prefabs/TownArt";

    // R2 id -> existing prefab (null = temporary placeholder).
    public static readonly Dictionary<string, string> ExistingArt = new Dictionary<string, string>
    {
        ["harbor_hut"] = "Town_Resident_01", ["stone_house"] = "Town_Resident_03",
        ["stilt_house"] = "Town_Resident_02", ["courtyard_house"] = "Town_Resident_05",
        ["row_house"] = "Town_Resident_04", ["villa"] = "Town_Resident_06",
        ["stall"] = "Town_Commercial_01", ["grocery"] = "Town_Commercial_02",
        ["cafe"] = "Town_Commercial_03", ["fish_shop"] = "Town_Commercial_04",
        ["pottery_shop"] = "Town_Commercial_05", ["coastal_restaurant"] = "Town_Commercial_06",
        ["farm"] = "Town_FarmLand_01", ["lookout"] = "Town_Decoration_04",
        ["big_tree"] = "Town_Decoration_01", ["fountain"] = "Town_Decoration_02",
        ["heart_of_sea"] = "Town_Decoration_03", ["road"] = "Town_Road_01",
    };

    static string PlaceholderPath(string id) => PlaceholderDir + "/R3Placeholder_" + id + ".prefab";

    public static string PrefabPathFor(string id)
    {
        return ExistingArt.TryGetValue(id, out string art) ? TownArtDir + "/" + art + ".prefab" : PlaceholderPath(id);
    }

    public static bool UsesPlaceholder(string id) => !ExistingArt.ContainsKey(id);

    public static BuildingType LegacyType(string cat)
    {
        switch (cat)
        {
            case "residence": return BuildingType.Residential;
            case "commerce": return BuildingType.Commercial;
            case "production": return BuildingType.Farmland;
            case "road": return BuildingType.Road;
            default: return BuildingType.Decoration;
        }
    }

    // Legacy day-10 FinaleManager compatibility roles (new R3 skills stay pending).
    public static void DefenseCompat(ER3BuildingDef d, out TowerRole role, out bool doesNotBecomeTower)
    {
        role = TowerRole.Single;
        doesNotBecomeTower = true;
        if (d.cat == "residence" || d.cat == "commerce") { doesNotBecomeTower = false; return; }
        if (d.cat == "production" || d.cat == "road") { doesNotBecomeTower = false; return; }
        switch (d.id)
        {
            case "big_tree": role = TowerRole.Single; doesNotBecomeTower = false; break;
            case "lookout": role = TowerRole.Aoe; doesNotBecomeTower = false; break;
            case "fountain": role = TowerRole.Slow; doesNotBecomeTower = true; break;
            case "heart_of_sea": role = TowerRole.Single; doesNotBecomeTower = false; break;
            default: doesNotBecomeTower = true; break;
        }
    }

    [MenuItem("EconomyR3/生成全部 R3 资产 (real map / 32 BuildingData / database / placeholders)")]
    public static void BuildAll()
    {
        GenerateRealMap();
        GeneratePlaceholderArt();
        GeneratePlaceholderPrefabs();
        GenerateBuildingData();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[R3] BuildAll finished");
    }

    public static void BuildAllBatch()
    {
        try { BuildAll(); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogError("[R3] BuildAll failed: " + e); EditorApplication.Exit(1); }
    }

    // ---------------------------------------------------------------- real map
    public static void GenerateRealMap()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var bm = UnityEngine.Object.FindObjectOfType<BuildManager>();
        var area = UnityEngine.Object.FindObjectOfType<BuildableArea>();
        if (bm == null || area == null) throw new Exception("SampleScene missing BuildManager/BuildableArea");
        byte[] png = File.ReadAllBytes("Assets/Resources/IslandR52/island_r52_mask.png");
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(png)) throw new Exception("island mask decode failed");
        var px = tex.GetPixels32();
        var alpha = ER3RealMap.AlphaGrid(px, tex.width, tex.height);
        var map = ER3RealMap.BuildFromScene(bm, area, alpha, tex.width, tex.height, ER3RealMap.FountainX, ER3RealMap.FountainY);
        UnityEngine.Object.DestroyImmediate(tex);

        Directory.CreateDirectory(ResDir);
        var json = map.ToJson();
        var counts = new Dictionary<string, object>();
        for (int k = 0; k < 4; k++)
        {
            int n = 0;
            foreach (byte c in map.cells) if (c == k) n++;
            counts[k.ToString()] = n;
        }
        json["meta"] = new Dictionary<string, object>
        {
            ["source_scene"] = "Assets/Scenes/SampleScene.unity",
            ["source_mask"] = "Assets/Resources/IslandR52/island_r52_mask.png",
            ["plate_rect"] = new List<object> { (double)ER3RealMap.X0, (double)ER3RealMap.X1, (double)ER3RealMap.Y0, (double)ER3RealMap.Y1 },
            ["shallow_band"] = ER3RealMap.ShallowBand,
            ["counts"] = counts,
        };
        string outPath = ResDir + "/real_map_r55.json";
        File.WriteAllText(outPath, ER3Json.Write(json, false), new UTF8Encoding(false));
        AssetDatabase.Refresh();
        Debug.Log($"[R3] real map hash={map.terrainHash} counts={ER3Json.Write(counts)} -> {outPath}");
    }

    // ---------------------------------------------------------------- placeholders
    static Color CatColor(string cat)
    {
        switch (cat)
        {
            case "residence": return new Color(0.30f, 0.50f, 0.78f, 1f);
            case "commerce": return new Color(0.84f, 0.55f, 0.24f, 1f);
            case "production": return new Color(0.30f, 0.62f, 0.36f, 1f);
            case "public": return new Color(0.80f, 0.70f, 0.26f, 1f);
            case "scenery": return new Color(0.24f, 0.64f, 0.62f, 1f);
            default: return new Color(0.52f, 0.52f, 0.52f, 1f);
        }
    }

    static string PlaceholderSpriteName(string cat) => "r3_placeholder_" + cat;

    static void WritePlaceholderPng(string cat)
    {
        Directory.CreateDirectory(PlaceholderArtDir);
        const int W = 64, H = 32;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        var px = new Color32[W * H];
        Color c = CatColor(cat);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = Math.Abs((x + 0.5f - W * 0.5f) / (W * 0.5f - 2f));
                float dy = Math.Abs((y + 0.5f - H * 0.5f) / (H * 0.5f - 2f));
                float d = dx + dy;
                Color32 col = new Color32(0, 0, 0, 0);
                if (d <= 1f)
                {
                    // Temporary placeholder tile: category colour with dashed border + center diamond.
                    bool border = d > 0.80f;
                    bool dash = ((x / 4 + y / 4) & 1) == 0;
                    float a = border ? (dash ? 0.95f : 0.35f) : 0.62f;
                    float shade = 0.72f + 0.28f * (1f - d);
                    col = new Color(c.r * shade, c.g * shade, c.b * shade, a);
                    if (d <= 0.26f) col = new Color(1f, 0.98f, 0.9f, 0.95f);
                }
                px[y * W + x] = col;
            }
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(PlaceholderArtDir + "/" + PlaceholderSpriteName(cat) + ".png", tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    public static void GeneratePlaceholderArt()
    {
        var cfg = EconomyR3Mode.Config;
        var cats = new HashSet<string>();
        foreach (var d in cfg.buildings) cats.Add(d.cat);
        foreach (string cat in cats)
        {
            WritePlaceholderPng(cat);
            string path = PlaceholderArtDir + "/" + PlaceholderSpriteName(cat) + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 64f / (float)(0.2 * Math.Sqrt(2)); // 1x1 footprint diamond
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 256;
            imp.isReadable = false;
            imp.SaveAndReimport();
        }
        Debug.Log("[R3] placeholder art imported for " + cats.Count + " categories");
    }

    public static void GeneratePlaceholderPrefabs()
    {
        Directory.CreateDirectory(PlaceholderDir);
        var cfg = EconomyR3Mode.Config;
        foreach (var d in cfg.buildings)
        {
            if (!UsesPlaceholder(d.id)) continue;
            string spritePath = PlaceholderArtDir + "/" + PlaceholderSpriteName(d.cat) + ".png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (sprite == null) throw new Exception("missing placeholder sprite " + spritePath);
            var root = new GameObject("R3Placeholder_" + d.id);
            root.transform.localPosition = Vector3.zero;
            root.transform.localScale = Vector3.one * ((d.w + d.h) * 0.5f);
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "Building";
            sr.sortingOrder = 0;
            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector2(0.27f, 0.135f);
            box.center = Vector3.zero;
            root.AddComponent<IsometricSorter>();
            var bi = root.AddComponent<BuildingInstance>();
            var marker = root.AddComponent<EconomyR3PlaceholderMarker>();
            marker.r2Id = d.id;
            var bubble = new GameObject("InteractionBubble");
            bubble.transform.SetParent(root.transform, false);
            bubble.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var bsr = bubble.AddComponent<SpriteRenderer>();
            bsr.sortingLayerName = "Building";
            bsr.sortingOrder = 1;
            bubble.SetActive(false);
            var so = new SerializedObject(bi);
            var prop = so.FindProperty("interactionBubble");
            if (prop != null) prop.objectReferenceValue = bubble;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PlaceholderPath(d.id));
            UnityEngine.Object.DestroyImmediate(root);
        }
        Debug.Log("[R3] placeholder prefabs written");
    }

    // ---------------------------------------------------------------- building data
    public static void GenerateBuildingData()
    {
        Directory.CreateDirectory(DataDir);
        var cfg = EconomyR3Mode.Config;
        var list = new List<BuildingData>();
        foreach (var d in cfg.buildings)
        {
            string path = DataDir + "/" + d.id + ".asset";
            var bd = AssetDatabase.LoadAssetAtPath<BuildingData>(path);
            if (bd == null)
            {
                bd = ScriptableObject.CreateInstance<BuildingData>();
                AssetDatabase.CreateAsset(bd, path);
            }
            bd.name = d.id;
            bd.buildingName = d.name;
            bd.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPathFor(d.id));
            if (bd.prefab == null) throw new Exception("prefab missing for " + d.id + ": " + PrefabPathFor(d.id));
            bd.cost = (int)Math.Round(d.cost);
            bd.width = d.w;
            bd.height = d.h;
            bd.buildingType = LegacyType(d.cat);
            bd.rewards = d.cat == "residence" ? (int)Math.Round(d.income) : 0;
            bd.rewardsTime = 0;
            bd.population = d.pop;
            bd.goodsNeeded = 0;
            bd.unlockDay = d.gift ? 99 : d.day;
            bd.newGamePlusOnly = d.ng_only;
            bd.isTrueVersion = false;
            bd.isSpecialReplacement = false;
            DefenseCompat(d, out TowerRole role, out bool noTower);
            bd.towerRole = role;
            bd.doesNotBecomeTower = noTower;
            bd.windowAnchors = new Vector2[0];
            EditorUtility.SetDirty(bd);
            list.Add(bd);
        }
        string dbPath = ResDir + "/BuildingDatabaseR3.asset";
        var db = AssetDatabase.LoadAssetAtPath<BuildingDatabase>(dbPath);
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<BuildingDatabase>();
            AssetDatabase.CreateAsset(db, dbPath);
        }
        db.allBuildings = list;
        EditorUtility.SetDirty(db);
        Debug.Log("[R3] building data assets: " + list.Count);
    }

    // Dump the 32-building mapping table for docs/review.
    public static string DumpMappingTable()
    {
        var cfg = EconomyR3Mode.Config;
        var sb = new StringBuilder();
        sb.AppendLine("id\tname\tcat\tw\th\tcost\tday\tng_only\tprefab\tart_state\ttrue_eligible\tdefense_integration");
        foreach (var d in cfg.buildings)
        {
            string prefab = PrefabPathFor(d.id);
            string state = UsesPlaceholder(d.id) ? "placeholder_temporary" : "existing_ref";
            sb.AppendLine($"{d.id}\t{d.name}\t{d.cat}\t{d.w}\t{d.h}\t{d.cost}\t{d.day}\t{d.ng_only}\t{prefab}\t{state}\t{d.true_eligible}\t{EconomyR3Text.DefenseIntegration(d)}");
        }
        return sb.ToString();
    }

    public static void DumpMappingToFile()
    {
        Directory.CreateDirectory("Tools/EconomyR3/out");
        File.WriteAllText("Tools/EconomyR3/out/mapping_table.tsv", DumpMappingTable(), new UTF8Encoding(false));
        Debug.Log("[R3] mapping table written");
    }
}
