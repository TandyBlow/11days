// Builds the isolated Strata stage scene with the game's initial layout.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ElevenDays.Strata
{
    public static class StageLayout
    {
        const string Folder = "Assets/StrataShowcase/";
        const string IslandPath = Folder + "Island.unity";
        const string StagePath = Folder + "IslandStage.unity";
        const string CsvPath = Folder + "Footprints.csv";
        const string SetPath = Folder + "VillageSet.csv";
        const string RootName = "Initial layout (game assets)";

        [MenuItem("Tools/11days/Strata/Rebuild stage layout")]
        public static void Build()
        {
            if (!File.Exists(StagePath))
            {
                if (!AssetDatabase.CopyAsset(IslandPath, StagePath))
                    throw new IOException("Could not copy Island.unity");
                AssetDatabase.Refresh();
            }
            var scene = EditorSceneManager.OpenScene(StagePath);
            var old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var root = new GameObject(RootName);
            var road = new Dictionary<long, bool>();
            var rows = new List<Row>();
            var lines = File.ReadAllLines(CsvPath);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var f = lines[i].Split(',');
                var r = new Row
                {
                    asset = f[0],
                    x = int.Parse(f[1], CultureInfo.InvariantCulture),
                    y = int.Parse(f[2], CultureInfo.InvariantCulture),
                    w = int.Parse(f[3], CultureInfo.InvariantCulture),
                    h = int.Parse(f[4], CultureInfo.InvariantCulture),
                    ax = float.Parse(f[5], CultureInfo.InvariantCulture),
                    an = float.Parse(f[6], CultureInfo.InvariantCulture),
                    maxH = float.Parse(f[9], CultureInfo.InvariantCulture),
                };
                rows.Add(r);
                if (r.asset.StartsWith("Road")) Mark(road, r);
            }
            if (File.Exists(SetPath)) AddSet(rows, road);

            var cel = Resources.Load<Material>("Day1CelSprite");
            var up = new Vector3(0f, Mathf.Cos(Mathf.Deg2Rad * 30f), Mathf.Sin(Mathf.Deg2Rad * 30f));
            foreach (var r in rows)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Data/" + r.asset + ".asset");
                if (data == null) throw new InvalidDataException("Missing BuildingData " + r.asset);
                var prefab = (GameObject)data.GetType().GetField("prefab").GetValue(data);
                if (prefab == null) { Debug.LogWarning("[StageLayout] no prefab for " + r.asset); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var bubble = go.transform.Find("InteractionBubble");
                if (bubble != null) UnityEngine.Object.DestroyImmediate(bubble.gameObject);
                foreach (var c in go.GetComponents<Component>())
                    if (!(c is Transform) && !(c is SpriteRenderer))
                        UnityEngine.Object.DestroyImmediate(c);
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                    if (c is Collider) UnityEngine.Object.DestroyImmediate(c);

                go.name = r.asset + " (" + r.x + "," + r.y + ")";
                var pos = new Vector3(r.ax, r.maxH + .002f, r.an);
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
                var s = go.transform.localScale;
                float k = r.asset == "Decoration_02" ? .08f : s.x;
                go.transform.localScale = new Vector3(k * .93f, k * .93f, s.z);

                var sr = go.GetComponent<SpriteRenderer>();
                if (sr == null) continue;
                sr.sortingLayerName = "Building";
                sr.sortingOrder = -Mathf.RoundToInt(Vector3.Dot(up, pos) * 100f)
                                  + (r.asset.StartsWith("Decoration") ? 10 : 0);
                if (r.asset.StartsWith("Road")) sr.sprite = Resources.Load<Sprite>("Ground/Road/road_" + RoadMask(road, r).ToString("00"));
                if (r.asset.StartsWith("Resident") || r.asset.StartsWith("Decoration")) sr.sharedMaterial = cel;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, StagePath);
            AssetDatabase.Refresh();
            Debug.Log("[StageLayout] built " + rows.Count + " entries");
        }

        static void AddSet(List<Row> rows, Dictionary<long, bool> road)
        {
            Physics.SyncTransforms();
            float s2 = Mathf.Sqrt(2f);
            var lines = File.ReadAllLines(SetPath);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var f = lines[i].Split(',');
                var r = new Row
                {
                    asset = f[0],
                    x = int.Parse(f[1], CultureInfo.InvariantCulture),
                    y = int.Parse(f[2], CultureInfo.InvariantCulture),
                    w = int.Parse(f[3], CultureInfo.InvariantCulture),
                    h = int.Parse(f[4], CultureInfo.InvariantCulture),
                };
                float a = .2f * r.x - 4f, b = .2f * r.y - 12.4f;
                r.ax = -4.4f + .93f * (a - b) / s2;
                r.an = -4.8f + .93f * (a + b) / s2;
                float top = float.MinValue;
                for (int u = 0; u < 5; u++)
                    for (int w = 0; w < 5; w++)
                    {
                        float ca = .2f * (r.x + (u + .5f) * r.w / 5f) - 4f;
                        float cb = .2f * (r.y + (w + .5f) * r.h / 5f) - 12.4f;
                        var p = new Vector3(-4.4f + .93f * (ca - cb) / s2, 20f, -4.8f + .93f * (ca + cb) / s2);
                        if (Physics.Raycast(p, Vector3.down, out var hit, 40f) && hit.collider.name == "Terrace")
                            top = Mathf.Max(top, hit.point.y);
                    }
                if (top == float.MinValue)
                {
                    Debug.LogWarning("[StageLayout] no terrace under " + r.asset + " " + r.x + "," + r.y);
                    continue;
                }
                r.maxH = top;
                rows.Add(r);
                if (r.asset.StartsWith("Road")) Mark(road, r);
            }
        }

        static void Mark(Dictionary<long, bool> map, Row r)        {
            for (int x = r.x; x < r.x + r.w; x++)
                for (int y = r.y; y < r.y + r.h; y++)
                    map[(long)x << 32 | (uint)y] = true;
        }

        static bool Has(Dictionary<long, bool> map, int x, int y) => map.ContainsKey((long)x << 32 | (uint)y);

        static int RoadMask(Dictionary<long, bool> map, Row r)
        {
            int m = 0;
            if (Has(map, r.x + r.w, r.y + r.h / 2)) m |= 1;
            if (Has(map, r.x + r.w / 2, r.y + r.h)) m |= 2;
            if (Has(map, r.x - 1, r.y + r.h / 2)) m |= 4;
            if (Has(map, r.x + r.w / 2, r.y - 1)) m |= 8;
            return m;
        }

        class Row
        {
            public string asset;
            public int x, y, w, h;
            public float ax, an, maxH;
        }
    }
}
