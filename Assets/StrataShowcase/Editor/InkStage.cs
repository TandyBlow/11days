// Builds the ink (CIPR) variant of the stage scene; island meshes only.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ElevenDays.Strata
{
    public static class InkStage
    {
        const string Folder = "Assets/StrataShowcase/";
        const string StagePath = Folder + "IslandStage.unity";
        const string InkPath = Folder + "IslandStageInk.unity";
        const string MatPath = Folder + "CIPR/T_Rock.mat";
        const string Tex = Folder + "CIPR/Textures/";

        [MenuItem("Tools/11days/Strata/Rebuild ink stage")]
        public static void Build()
        {
            if (!File.Exists(StagePath)) StageLayout.Build();
            if (File.Exists(InkPath)) AssetDatabase.DeleteAsset(InkPath);
            if (!AssetDatabase.CopyAsset(StagePath, InkPath)) throw new IOException("copy stage failed");
            var scene = EditorSceneManager.OpenScene(InkPath);
            var shader = Shader.Find("WJDR/CIPR_01_Island");
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (shader == null || baseMat == null) throw new IOException("CIPR assets missing");
            Texture2D Tex2(string name)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + name + ".png");
                if (t == null) throw new IOException("missing texture " + name);
                return t;
            }
            var ramp = Tex2("OutlineColorRemap");
            var mask = Tex2("CIP_OutLine_MC");
            var paper = Tex2("qb01_h");
            var map = new System.Collections.Generic.Dictionary<Material, Material>();
            int n = 0;
            foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
            {
                var src = r.sharedMaterial;
                if (src == null || src.shader.name != "11days/Strata/Gouache") continue;
                if (!map.TryGetValue(src, out var m))
                {
                    m = new Material(baseMat);
                    m.shader = shader;
                    m.SetVector("_Color", src.GetVector("_Pigment"));
                    m.SetTexture("_ColorRemap", ramp);
                    m.SetTexture("_MatCap", mask);
                    m.SetTexture("_Noise", paper);
                    m.SetTexture("_Stroke", paper);
                    m.SetFloat("_OutlineWidth0", 0.45f);
                    m.SetFloat("_OutlineWidth1", 0.25f);
                    map.Add(src, m);
                }
                r.sharedMaterial = m;
                n++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, InkPath);
            Debug.Log("[InkStage] " + n + " renderers, " + map.Count + " materials");
        }
    }
}
