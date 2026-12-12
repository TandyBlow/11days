// Stage-only art pass: palette, materials, contact shadows, lighting.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ElevenDays.Strata
{
    public static class ArtStage
    {
        const string Folder = "Assets/StrataShowcase/";
        const string StagePath = Folder + "IslandStage.unity";
        const string ArtPath = Folder + "IslandStageArt.unity";
        const string CsvPath = Folder + "Footprints.csv";
        const string SetPath = Folder + "VillageSet.csv";
        const string ShadowTex = Folder + "Art/shadow_soft.png";

        [MenuItem("Tools/11days/Strata/Rebuild art stage")]
        public static void Build()
        {
            if (!File.Exists(StagePath)) StageLayout.Build();
            if (File.Exists(ArtPath)) AssetDatabase.DeleteAsset(ArtPath);
            if (!AssetDatabase.CopyAsset(StagePath, ArtPath)) throw new IOException("copy stage failed");
            var scene = EditorSceneManager.OpenScene(ArtPath);

            var land = Shader.Find("11days/Strata/GouacheArt");
            var sea = Shader.Find("11days/Strata/ShallowsArt");
            if (land == null || sea == null) throw new IOException("art shaders missing");
            var map = new Dictionary<Material, Material>();
            foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
            {
                var src = r.sharedMaterial;
                if (!src) continue;
                var n = src.shader.name;
                if (n == "11days/Strata/Gouache")
                {
                    if (!map.TryGetValue(src, out var m))
                    {
                        m = new Material(land);
                        m.SetVector("_Pigment", src.GetVector("_Pigment"));
                        m.SetFloat("_Cull", src.GetFloat("_Cull"));
                        m.SetFloat("_Meadow", src.GetFloat("_Meadow"));
                        m.SetFloat("_Leaf", src.GetFloat("_Leaf"));
                        bool meadow = src.GetFloat("_Meadow") > .5f, leaf = src.GetFloat("_Leaf") > .5f;
                        m.SetFloat("_Broad", meadow ? 1f : .35f);
                        m.SetFloat("_Rock", !meadow && !leaf ? 1f : 0f);
                        map.Add(src, m);
                    }
                    r.sharedMaterial = m;
                }
                else if (n == "11days/Strata/Shallows")
                {
                    if (!map.TryGetValue(src, out var m))
                    {
                        m = new Material(sea);
                        m.SetVector("_Pigment", src.GetVector("_Pigment"));
                        map.Add(src, m);
                    }
                    r.sharedMaterial = m;
                }
            }

            var sun = GameObject.Find("Late sun");
            if (sun)
            {
                var l = sun.GetComponent<Light>();
                if (l) { l.intensity = .88f; l.color = new Color(1f, .94f, .84f); }
            }
            RenderSettings.ambientSkyColor = new Color(.50f, .55f, .60f);
            RenderSettings.ambientEquatorColor = new Color(.50f, .48f, .45f);
            RenderSettings.ambientGroundColor = new Color(.44f, .39f, .34f);

            ContactShadows();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ArtPath);
            Debug.Log("[ArtStage] built " + ArtPath);
        }

        static void ContactShadows()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ShadowTex);
            if (tex == null) throw new IOException("missing shadow texture");
            var mat = new Material(Shader.Find("Unlit/Transparent")) { mainTexture = tex };
            var old = GameObject.Find("Contact shadows");
            if (old) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject("Contact shadows");
            Physics.SyncTransforms();
            float s2 = Mathf.Sqrt(2f);
            int n = 0;
            void Add(string asset, int x, int y, int w, int h, float cx, float cn)
            {
                if (asset.StartsWith("Road")) return;
                var hit = Physics.Raycast(new Vector3(cx, 20f, cn), Vector3.down, out var hh, 40f) ? hh : default(RaycastHit);
                if (!hit.collider || hit.collider.name != "Terrace") return;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "Shadow " + asset + " (" + x + "," + y + ")";
                q.transform.SetParent(root.transform);
                q.transform.position = new Vector3(cx, hit.point.y + .004f, cn);
                q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                q.transform.localScale = new Vector3(w * .2f * .93f * 1.15f, h * .2f * .93f * 1.15f, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.sortingLayerName = "Default";
                mr.sortingOrder = -1000;
                n++;
            }

            var lines = File.ReadAllLines(CsvPath);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var f = lines[i].Split(',');
                Add(f[0], int.Parse(f[1], CultureInfo.InvariantCulture), int.Parse(f[2], CultureInfo.InvariantCulture),
                    int.Parse(f[3], CultureInfo.InvariantCulture), int.Parse(f[4], CultureInfo.InvariantCulture),
                    float.Parse(f[7], CultureInfo.InvariantCulture), float.Parse(f[8], CultureInfo.InvariantCulture));
            }
            lines = File.ReadAllLines(SetPath);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var f = lines[i].Split(',');
                int x = int.Parse(f[1], CultureInfo.InvariantCulture), y = int.Parse(f[2], CultureInfo.InvariantCulture);
                int w = int.Parse(f[3], CultureInfo.InvariantCulture), h = int.Parse(f[4], CultureInfo.InvariantCulture);
                float a = .2f * (x + w * .5f) - 4f, b = .2f * (y + h * .5f) - 12.4f;
                Add(f[0], x, y, w, h, -4.4f + .93f * (a - b) / s2, -4.8f + .93f * (a + b) / s2);
            }
            Debug.Log("[ArtStage] shadows " + n);
        }
    }
}
