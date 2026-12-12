// Builds the R48 sprite lab: original vs variant sprites on the stage terrain.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ElevenDays.Strata
{
    public static class LabStage
    {
        const string Folder = "Assets/StrataShowcase/";
        const string StagePath = Folder + "IslandStage.unity";
        const string LabPath = Folder + "IslandLab.unity";
        const string Lab = Folder + "Art/SpriteLab/";
        const string ShadowTex = Folder + "Art/shadow_soft.png";
        const string Cel = "Assets/Resources/Day1CelSprite.mat";

        [MenuItem("Tools/11days/Strata/Rebuild sprite lab")]
        public static void Build()
        {
            if (!File.Exists(StagePath)) StageLayout.Build();
            if (File.Exists(LabPath)) AssetDatabase.DeleteAsset(LabPath);
            if (!AssetDatabase.CopyAsset(StagePath, LabPath)) throw new IOException("copy stage failed");
            var scene = EditorSceneManager.OpenScene(LabPath);
            var cel = AssetDatabase.LoadAssetAtPath<Material>(Cel);
            var shad = AssetDatabase.LoadAssetAtPath<Texture2D>(ShadowTex);
            var old = GameObject.Find("Sprite lab");
            if (old) Object.DestroyImmediate(old);
            var village = GameObject.Find("Initial layout (game assets)");
            if (village) village.SetActive(false);
            var root = new GameObject("Sprite lab");
            Physics.SyncTransforms();

            var items = new[]
            {
                new Item("Resident_03", "Assets/Sprites/Resident_03_final.png", Lab + "Resident_03_lab.png", 4, 4),
                new Item("Shop_3", "Assets/Sprites/Shop_3.png", Lab + "Shop_3_lab.png", 4, 4),
                new Item("Farmland", "Assets/Sprites/Farmland_00_final.png", Lab + "Farmland_00_lab.png", 4, 4),
                new Item("Tree", "Assets/Sprites/Decoration_01.png", Lab + "Decoration_01_lab.png", 2, 2),
            };
            var shadowMat = new Material(Shader.Find("Unlit/Transparent")) { mainTexture = shad };
            int n = 0;
            for (int k = 0; k < items.Length; k++)
            {
                var it = items[k];
                var orig = AssetDatabase.LoadAssetAtPath<Sprite>(it.orig);
                var vari = Prep(it.variant, it.orig);
                for (int row = 0; row < 2; row++)
                {
                    var sp = row == 0 ? orig : vari;
                    if (!sp) throw new IOException("sprite missing " + it.variant);
                    float dx = (k - 1.5f) * 1.7f, dy = (row == 0 ? .7f : -.7f) * 1.4f;
                    var pos = new Vector3(-.32f + dx, 20f, -9.27f + 2f * dy);
                    if (!Physics.Raycast(pos, Vector3.down, out var hit, 40f) || hit.collider.name != "Terrace")
                        throw new IOException("no terrace at lab cell " + pos);
                    var go = new GameObject(it.name + (row == 0 ? " original" : " variant"));
                    go.transform.SetParent(root.transform);
                    go.transform.position = new Vector3(pos.x, hit.point.y + .002f, pos.z);
                    go.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
                    go.transform.localScale = new Vector3(.2f * .93f, .2f * .93f, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sp;
                    sr.sharedMaterial = cel;
                    sr.sortingLayerName = "Building";
                    sr.sortingOrder = -Mathf.RoundToInt(Vector3.Dot(new Vector3(0f, Mathf.Cos(Mathf.Deg2Rad * 30f), Mathf.Sin(Mathf.Deg2Rad * 30f)), go.transform.position) * 100f);
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.name = "Shadow " + it.name;
                    q.transform.SetParent(root.transform);
                    q.transform.position = new Vector3(pos.x, hit.point.y + .003f, pos.z);
                    q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    q.transform.localScale = new Vector3(it.w * .2f * .93f * 1.15f, it.h * .2f * .93f * 1.15f, 1f);
                    var mr = q.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = shadowMat;
                    mr.sortingOrder = -1000;
                    n++;
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, LabPath);
            Debug.Log("[LabStage] " + n + " sprites");
        }

        static Sprite Prep(string path, string original)
        {
            var oi = (TextureImporter)AssetImporter.GetAtPath(original);
            var os = new TextureImporterSettings();
            oi.ReadTextureSettings(os);
            var vi = AssetImporter.GetAtPath(path) as TextureImporter;
            if (vi == null) { AssetDatabase.ImportAsset(path); vi = AssetImporter.GetAtPath(path) as TextureImporter; }
            if (vi == null) throw new IOException("not a texture " + path);
            var vs = new TextureImporterSettings();
            vi.ReadTextureSettings(vs);
            vs.textureType = TextureImporterType.Sprite;
            vs.spriteAlignment = (int)SpriteAlignment.Custom;
            vs.spritePivot = os.spritePivot;
            vs.spritePixelsPerUnit = os.spritePixelsPerUnit;
            vs.spriteMeshType = os.spriteMeshType;
            vs.mipmapEnabled = false;
            vi.spriteImportMode = SpriteImportMode.Single;
            vi.SetTextureSettings(vs);
            vi.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        class Item
        {
            public string name, orig, variant;
            public int w, h;
            public Item(string n, string o, string v, int w, int h) { name = n; orig = o; variant = v; this.w = w; this.h = h; }
        }
    }
}
