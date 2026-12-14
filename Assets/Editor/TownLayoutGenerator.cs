// TownLayoutGenerator.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>按真实 BuildableArea 生成验收用自由建造布局 JSON。</summary>
public static class TownLayoutGenerator
{
    private const string OutDir = "../../town/layouts";
    private const int RandomCount = 24;

    private static int gridW, gridH;
    private static bool[,] map;
    private static BuildingDatabase db;
    private static BuildManager bm;
    private static Vector3 targetWorld = new Vector3(0.55f, 0.35f, 0f);

    private class Spec
    {
        public string key;
        public int dx, dy;
        public int state = -1;
        public int stock = -1;
        public int crop = 1;
    }

    private static readonly string[] AllKeys =
    {
        "FarmLand_01", "Resident_01", "Resident_02", "Resident_03", "Resident_04", "Resident_05", "Resident_06",
        "Road_01", "Commercial_01", "Commercial_02", "Commercial_03", "Commercial_04", "Commercial_05", "Commercial_06",
        "Decoration_01", "Decoration_02", "Decoration_03", "Decoration_04"
    };

    [MenuItem("游戏工具 (Game Tools)/生成验收布局")]
    public static void GenerateAll()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        bm = UnityEngine.Object.FindObjectOfType<BuildManager>();
        BuildableArea area = UnityEngine.Object.FindObjectOfType<BuildableArea>();
        db = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (bm == null || area == null || db == null)
        {
            Debug.LogError("[TownLayout] scene objects or database missing");
            return;
        }

        gridW = bm.gridWidth;
        gridH = bm.gridHeight;
        map = new bool[gridW, gridH];
        float cs = bm.cellSize;
        Vector3 half = bm.transform.TransformVector(new Vector3(cs, cs, 0f)) * 0.5f;
        int buildable = 0;
        for (int x = 0; x < gridW; x++)
        {
            for (int y = 0; y < gridH; y++)
            {
                Vector3 local = new Vector3(x * cs, y * cs, 0f) + bm.gridOrigin;
                Vector3 center = bm.transform.TransformPoint(local) + half;
                map[x, y] = area.IsWorldPointInside(center);
                if (map[x, y]) buildable++;
            }
        }
        Debug.Log($"[TownLayout] buildable={buildable}/{gridW * gridH} origin={bm.gridOrigin} cell={cs}");

        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
        Directory.CreateDirectory(outDir);
        List<string> index = new List<string>();

        WriteLayout(outDir, "empty_island", "空岛", new List<BuildingSaveData>(), index);
        foreach (string key in AllKeys)
        {
            List<BuildingSaveData> single = BuildRel(new List<Spec> { new Spec { key = key, dx = 0, dy = 0 } }, 0);
            string title = "单体 · " + Data(key).buildingName + "（" + key + "）";
            WriteLayout(outDir, "single_" + key, title, single, index);
        }

        WriteLayout(outDir, "row_same_type", "同类型成排 · 平房与道路",
            BuildRel(RowSameType(), 0), index);
        WriteLayout(outDir, "mixed_houses", "混合住宅街",
            BuildRel(MixedHouses(), 0), index);
        WriteLayout(outDir, "commercial_street", "商业街",
            BuildRel(CommercialStreet(), 0), index);
        WriteLayout(outDir, "farmland_village", "农田村落",
            BuildRel(FarmlandVillage(), 0), index);
        WriteLayout(outDir, "fountain_plaza", "喷泉广场",
            BuildRel(FountainPlaza(), 0), index);
        WriteLayout(outDir, "coastal_residential", "沿海住宅",
            BuildRel(CoastalResidential(), 1), index);
        WriteLayout(outDir, "high_density_mixed", "高密度混合小镇",
            BuildRel(HighDensityMixed(), 0), index);
        WriteLayout(outDir, "road_network", "道路网络",
            BuildRel(RoadNetwork(), 0), index);

        for (int i = 1; i <= RandomCount; i++)
        {
            List<BuildingSaveData> data = BuildRandom(1000 + i);
            WriteLayout(outDir, $"random_{i:00}", $"随机合法布局 #{i:00}", data, index);
        }

        File.WriteAllLines(Path.Combine(outDir, "index.txt"), index);
        WriteCellProbe(Path.Combine(outDir, "grid_cells_1280x720.txt"));
        AssetDatabase.Refresh();
        Debug.Log($"[TownLayout] wrote {index.Count} layouts to {outDir}");
    }

    private static void WriteCellProbe(string path)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("# x y wx wy sx sy buildable");
        const float ortho = 4.4f;
        float aspect = 1280f / 720f;
        for (int y = 0; y < gridH; y++)
        {
            for (int x = 0; x < gridW; x++)
            {
                Vector3 w = CellWorld(x + 0.5f, y + 0.5f);
                float sx = 640f + (w.x - 0.55f) / (ortho * aspect) * 640f;
                float sy = 360f - (w.y - 0.35f) / ortho * 360f;
                sb.Append(x).Append(' ').Append(y).Append(' ')
                    .Append(w.x.ToString("0.000")).Append(' ').Append(w.y.ToString("0.000")).Append(' ')
                    .Append(sx.ToString("0.0")).Append(' ').Append(sy.ToString("0.0")).Append(' ')
                    .Append(map[x, y] ? 1 : 0).AppendLine();
            }
        }
        File.WriteAllText(path, sb.ToString());
    }

    private static void WriteLayout(string dir, string name, string title, List<BuildingSaveData> buildings, List<string> index)
    {
        if (buildings == null)
        {
            Debug.LogError("[TownLayout] failed " + name);
            return;
        }
        FreeBuildLayout layout = new FreeBuildLayout { buildings = buildings };
        File.WriteAllText(Path.Combine(dir, name + ".json"), JsonUtility.ToJson(layout, true));
        index.Add(name + "|" + title + "|" + buildings.Count);
    }

    private static BuildingData Data(string key)
    {
        return db.allBuildings.First(b => b != null && b.name == key);
    }

    private static Spec Road(int dx, int dy) => new Spec { key = "Road_01", dx = dx, dy = dy };

    private static List<Spec> RowSameType()
    {
        List<Spec> s = new List<Spec>();
        for (int i = 0; i < 8; i++) s.Add(Road(2 * i, -2));
        for (int i = 0; i < 4; i++) s.Add(new Spec { key = "Resident_01", dx = 4 * i, dy = 0 });
        return s;
    }

    private static List<Spec> MixedHouses()
    {
        List<Spec> s = new List<Spec>();
        for (int i = 0; i < 12; i++) s.Add(Road(2 * i, -2));
        for (int i = 0; i < 6; i++) s.Add(new Spec { key = "Resident_0" + (i + 1), dx = 4 * i, dy = 0 });
        s.Add(new Spec { key = "Decoration_01", dx = 0, dy = -6 });
        s.Add(new Spec { key = "Resident_01", dx = 4, dy = -6 });
        s.Add(new Spec { key = "Decoration_01", dx = 10, dy = -6 });
        s.Add(new Spec { key = "Resident_02", dx = 12, dy = -6 });
        s.Add(new Spec { key = "Decoration_01", dx = 20, dy = -6 });
        return s;
    }

    private static List<Spec> CommercialStreet()
    {
        List<Spec> s = new List<Spec>();
        for (int i = 0; i < 12; i++) s.Add(Road(2 * i, -2));
        for (int i = 0; i < 6; i++)
            s.Add(new Spec { key = "Commercial_0" + (i + 1), dx = 4 * i, dy = 0 });
        s.Add(new Spec { key = "Decoration_01", dx = 2, dy = -5 });
        s.Add(new Spec { key = "Decoration_01", dx = 18, dy = -5 });
        return s;
    }

    private static List<Spec> FarmlandVillage()
    {
        List<Spec> s = new List<Spec>();
        for (int i = 0; i < 8; i++) s.Add(Road(2 * i, -2));
        s.Add(new Spec { key = "Resident_02", dx = 0, dy = 0 });
        s.Add(new Spec { key = "Decoration_01", dx = 5, dy = 0 });
        s.Add(new Spec { key = "Resident_01", dx = 8, dy = 0 });
        s.Add(new Spec { key = "Decoration_01", dx = 13, dy = 0 });
        for (int row = 0; row < 2; row++)
            for (int col = 0; col < 4; col++)
                s.Add(new Spec { key = "FarmLand_01", dx = 4 * col, dy = 4 + 4 * row, crop = (col + row) % 3 == 0 ? 0 : 1 });
        return s;
    }

    private static List<Spec> FountainPlaza()
    {
        List<Spec> s = new List<Spec>();
        for (int i = -4; i <= 6; i++) s.Add(Road(2 * i, -2));
        s.Add(new Spec { key = "Decoration_02", dx = 0, dy = 0 });
        s.Add(new Spec { key = "Decoration_04", dx = -8, dy = 0 });
        s.Add(new Spec { key = "Commercial_03", dx = -4, dy = 0 });
        s.Add(new Spec { key = "Commercial_05", dx = 8, dy = 0 });
        s.Add(new Spec { key = "Decoration_01", dx = -8, dy = 4 });
        s.Add(new Spec { key = "Decoration_01", dx = 12, dy = 4 });
        return s;
    }

    private static List<Spec> CoastalResidential()
    {
        List<Spec> s = new List<Spec>();
        for (int i = 0; i < 8; i++) s.Add(Road(2 * i, -2));
        string[] houses = { "Resident_03", "Resident_02", "Resident_01", "Resident_02" };
        for (int i = 0; i < 4; i++)
            s.Add(new Spec { key = houses[i], dx = 4 * i, dy = 0 });
        s.Add(new Spec { key = "Decoration_01", dx = 2, dy = -5 });
        s.Add(new Spec { key = "Decoration_01", dx = 14, dy = -5 });
        return s;
    }

    private static List<Spec> HighDensityMixed()
    {
        List<Spec> s = new List<Spec>();
        for (int i = 0; i < 8; i++)
        {
            s.Add(Road(2 * i, -2));
            s.Add(Road(2 * i, 4));
        }
        string[] south = { "Resident_01", "Resident_02", "Commercial_01", "Resident_01" };
        string[] middle = { "Commercial_02", "Resident_03", "Commercial_03", "Resident_02" };
        string[] north = { "Resident_04", "Commercial_04", "Resident_05", "Resident_06" };
        for (int i = 0; i < 4; i++)
        {
            s.Add(new Spec { key = south[i], dx = 4 * i, dy = -6 });
            s.Add(new Spec { key = middle[i], dx = 4 * i, dy = 0 });
            s.Add(new Spec { key = north[i], dx = 4 * i, dy = 6 });
        }
        return s;
    }

    private static List<Spec> RoadNetwork()
    {
        List<Spec> s = new List<Spec>();
        for (int i = 0; i < 8; i++) s.Add(Road(2 * i, 0));
        s.Add(Road(6, 2));
        s.Add(Road(6, 4));
        s.Add(Road(14, 2));
        s.Add(new Spec { key = "Resident_01", dx = 0, dy = 2 });
        s.Add(new Spec { key = "Resident_02", dx = 10, dy = 2 });
        s.Add(new Spec { key = "Commercial_01", dx = 0, dy = -4 });
        s.Add(new Spec { key = "Commercial_02", dx = 4, dy = -4 });
        s.Add(new Spec { key = "Commercial_03", dx = 8, dy = -4 });
        s.Add(new Spec { key = "Commercial_04", dx = 12, dy = -4 });
        return s;
    }

    private static List<Spec> RandomSpecs(int seed)
    {
        System.Random rng = new System.Random(seed);
        int slots = 3 + rng.Next(3);
        bool vertical = rng.Next(2) == 0;
        List<Spec> s = new List<Spec>();
        for (int i = 0; i < slots * 2; i++) s.Add(Road(2 * i, 0));

        for (int row = 0; row < 2; row++)
        {
            int baseY = row == 0 ? 2 : -4;
            for (int i = 0; i < slots; i++)
            {
                int roll = rng.Next(100);
                int bx = 4 * i;
                if (roll < 42)
                {
                    s.Add(new Spec { key = "Resident_0" + (1 + rng.Next(6)), dx = bx, dy = baseY });
                }
                else if (roll < 74)
                {
                    s.Add(new Spec { key = "Commercial_0" + (1 + rng.Next(6)), dx = bx, dy = baseY });
                }
                else if (roll < 90)
                {
                    s.Add(new Spec { key = "Decoration_01", dx = bx + 1, dy = baseY + (row == 0 ? 0 : 1) });
                }
            }
        }

        for (int i = 0; i < slots; i++)
        {
            int roll = rng.Next(100);
            if (roll < 28) s.Add(new Spec { key = "FarmLand_01", dx = 4 * i, dy = 6, crop = rng.Next(3) });
            else if (roll < 38) s.Add(new Spec { key = "Decoration_04", dx = 4 * i, dy = 6 });
            else if (roll < 52) s.Add(new Spec { key = "Decoration_01", dx = 4 * i + 1, dy = 7 });
            if (rng.Next(100) < 22) s.Add(new Spec { key = "FarmLand_01", dx = 4 * i, dy = -8, crop = rng.Next(3) });
        }

        if (vertical)
        {
            foreach (Spec spec in s)
            {
                int t = spec.dx;
                spec.dx = spec.dy;
                spec.dy = t;
            }
        }
        return s;
    }

    private static List<BuildingSaveData> BuildRandom(int seed)
    {
        for (int shrink = 0; shrink < 3; shrink++)
        {
            List<Spec> specs = RandomSpecs(seed + shrink * 100);
            List<BuildingSaveData> result = BuildRel(specs, 2);
            if (result != null && result.Count >= 8) return result;
        }
        return null;
    }

    // mode 0=靠镜头中心 1=靠西侧岸边 2=随机合法锚点(用种子)
    private static List<BuildingSaveData> BuildRel(List<Spec> specs, int mode)
    {
        List<Vector2Int> valid = new List<Vector2Int>();
        foreach (Vector2Int anchor in EnumerateAnchors(specs))
            valid.Add(anchor);
        if (valid.Count == 0) return null;

        int minDx = int.MaxValue, minDy = int.MaxValue, maxDx = int.MinValue, maxDy = int.MinValue;
        foreach (Spec spec in specs)
        {
            BuildingData d = Data(spec.key);
            minDx = Mathf.Min(minDx, spec.dx);
            minDy = Mathf.Min(minDy, spec.dy);
            maxDx = Mathf.Max(maxDx, spec.dx + d.width);
            maxDy = Mathf.Max(maxDy, spec.dy + d.height);
        }
        float bcx = (minDx + maxDx) * 0.5f;
        float bcy = (minDy + maxDy) * 0.5f;

        Vector2Int chosen;
        if (mode == 1)
        {
            chosen = valid.OrderBy(a => CellWorld(a.x + bcx, a.y + bcy).x).First();
        }
        else if (mode == 2)
        {
            System.Random rng = new System.Random(specs.Count * 7919 + minDx * 31 + minDy * 17 + maxDx * 13);
            chosen = valid[rng.Next(valid.Count)];
        }
        else
        {
            chosen = valid.OrderBy(a => (CellWorld(a.x + bcx, a.y + bcy) - targetWorld).sqrMagnitude).First();
        }

        List<BuildingSaveData> buildings = new List<BuildingSaveData>();
        foreach (Spec spec in specs)
        {
            BuildingData d = Data(spec.key);
            int x = chosen.x + spec.dx;
            int y = chosen.y + spec.dy;
            int state = spec.state >= 0 ? spec.state
                : d.buildingType == BuildingType.Farmland ? (int)BuildingInstance.BuildingState.rewardsRequired
                : (int)BuildingInstance.BuildingState.waiting;
            int stock = spec.stock >= 0 ? spec.stock
                : d.buildingType == BuildingType.Commercial ? d.goodsNeeded : 0;
            buildings.Add(new BuildingSaveData
            {
                buildingName = spec.key,
                gridX = x,
                gridY = y,
                currentState = (BuildingInstance.BuildingState)state,
                timer = 10f,
                stockCounter = stock,
                cropType = spec.crop,
                constructionStage = -1,
                rotation = 0
            });
        }
        return buildings;
    }

    private static IEnumerable<Vector2Int> EnumerateAnchors(List<Spec> specs)
    {
        for (int ax = 0; ax < gridW; ax++)
        {
            for (int ay = 0; ay < gridH; ay++)
            {
                if (ValidAt(specs, ax, ay)) yield return new Vector2Int(ax, ay);
            }
        }
    }

    private static bool ValidAt(List<Spec> specs, int ax, int ay)
    {
        HashSet<long> occ = new HashSet<long>();
        foreach (Spec spec in specs)
        {
            BuildingData d = Data(spec.key);
            int x = ax + spec.dx;
            int y = ay + spec.dy;
            if (x < 0 || y < 0 || x + d.width > gridW || y + d.height > gridH) return false;
            for (int i = 0; i < d.width; i++)
            {
                for (int j = 0; j < d.height; j++)
                {
                    int cx = x + i;
                    int cy = y + j;
                    if (!map[cx, cy]) return false;
                    long key = (long)cy * 1000 + cx;
                    if (!occ.Add(key)) return false;
                }
            }
        }
        return true;
    }

    private static Vector3 CellWorld(float x, float y)
    {
        float cs = bm.cellSize;
        Vector3 local = new Vector3(x * cs, y * cs, 0f) + bm.gridOrigin;
        return bm.transform.TransformPoint(local);
    }
}
