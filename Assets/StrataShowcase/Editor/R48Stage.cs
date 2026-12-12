// Builds the R48 village: R47 art base, cel sprites, sprite variants, seabed tint.
using System.Collections.Generic;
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
        const string Lab = Folder + "Art/SpriteLab/";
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

            var variants = new Dictionary<string, Sprite>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Lab }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith("_lab.png")) continue;
                var key = Path.GetFileNameWithoutExtension(path);
                key = key.Substring(0, key.Length - 4);
                var sp = PrepVariant(key);
                if (sp) variants[key] = sp;
            }

            int swapped = 0, styled = 0;
            var root = GameObject.Find(RootName);
            if (!root) throw new IOException("layout root missing");
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (!sr.sprite) continue;
                var name = sr.sprite.name;
                var key = name.EndsWith("_final") ? name.Substring(0, name.Length - 6) : name;
                if (variants.TryGetValue(key, out var v)) { sr.sprite = v; swapped++; }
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
            Debug.Log("[R48Stage] sprites swapped " + swapped + " cel " + styled
                      + " seabed " + seabed + " seaLevel " + sea);
        }

        // Match the original sprite's pivot and PPU so the swap keeps its footing.
        static Sprite PrepVariant(string key)
        {
            var vpath = Lab + key + "_lab.png";
            var opath = "Assets/Sprites/" + key + "_final.png";
            if (!File.Exists(opath)) opath = "Assets/Sprites/" + key + ".png";
            if (!File.Exists(vpath) || !File.Exists(opath)) return null;
            var oi = AssetImporter.GetAtPath(opath) as TextureImporter;
            var vi = AssetImporter.GetAtPath(vpath) as TextureImporter;
            if (oi == null || vi == null) return null;
            var os = new TextureImporterSettings();
            oi.ReadTextureSettings(os);
            var vs = new TextureImporterSettings();
            vi.ReadTextureSettings(vs);
            if (vs.spriteAlignment != (int)SpriteAlignment.Custom
                || Mathf.Abs(vs.spritePivot.y - os.spritePivot.y) > .001f
                || Mathf.Abs(vs.spritePixelsPerUnit - os.spritePixelsPerUnit) > .01f)
            {
                vs.spriteAlignment = (int)SpriteAlignment.Custom;
                vs.spritePivot = os.spritePivot;
                vs.spritePixelsPerUnit = os.spritePixelsPerUnit;
                vs.spriteMeshType = os.spriteMeshType;
                vs.mipmapEnabled = false;
                vi.spriteImportMode = SpriteImportMode.Single;
                vi.SetTextureSettings(vs);
                vi.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(vpath);
        }
    }
}
