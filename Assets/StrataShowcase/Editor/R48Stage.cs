// Builds the R48 village: R47 art base, cel on all shops, seabed tint.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ElevenDays.Strata
{
    public static class R48Stage
    {
        const string Folder = "Assets/StrataShowcase/";
        const string ArtPath = Folder + "IslandStageArt.unity";
        const string OutPath = Folder + "IslandStageR48.unity";
        const string RootName = "Initial layout (game assets)";

        [MenuItem("Tools/11days/Strata/Rebuild R48 stage")]
        public static void Build()
        {
            if (!File.Exists(ArtPath)) ArtStage.Build();
            if (File.Exists(OutPath)) AssetDatabase.DeleteAsset(OutPath);
            if (!AssetDatabase.CopyAsset(ArtPath, OutPath)) throw new IOException("copy art stage failed");
            var scene = EditorSceneManager.OpenScene(OutPath);

            var cel = Resources.Load<Material>("Day1CelSprite");
            if (!cel) throw new IOException("cel material missing");

            int styled = 0;
            var root = GameObject.Find(RootName);
            if (!root) throw new IOException("layout root missing");
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (!sr.sprite) continue;
                var key = sr.sprite.name;
                if (key.StartsWith("Resident") || key.StartsWith("Shop") || key.StartsWith("Decoration"))
                {
                    sr.sharedMaterial = cel;
                    styled++;
                }
            }

            float sea = .3f;
            var tide = GameObject.Find("Tide");
            if (tide)
            {
                var tr = tide.GetComponent<Renderer>();
                if (tr) sea = tr.bounds.max.y;
            }
            int seabed = 0;
            foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
                foreach (var m in r.sharedMaterials)
                    if (m && m.shader.name == "11days/Strata/GouacheArt" && m.GetFloat("_Meadow") > .5f)
                    {
                        m.SetFloat("_Seabed", 1f);
                        m.SetFloat("_SeaLevel", sea);
                        seabed++;
                    }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, OutPath);
            Debug.Log("[R48Stage] cel " + styled + " seabed " + seabed + " seaLevel " + sea);
        }
    }
}
