// Builds soft and layer-scoped watercolor variants of the stage scene.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterColorFilterSystem;

namespace ElevenDays.Strata
{
    public static class WatercolorStage
    {
        const string Folder = "Assets/StrataShowcase/";
        const string StagePath = Folder + "IslandStage.unity";
        const string WcPath = Folder + "IslandStageWatercolor.unity";
        const string SoftPath = Folder + "IslandStageWcSoft.unity";
        const string TerrainPath = Folder + "IslandStageWcTerrain.unity";
        const string BuildingsPath = Folder + "IslandStageWcBuildings.unity";
        const string Tex = Folder + "Watercolor/Textures/";

        static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + name);

        static void Configure(Toon toon)
        {
            var cfg = toon.CurrConfig;
            cfg.toon_warm = new Color(1.00f, .97f, .92f);
            cfg.toon_cool = new Color(.86f, .88f, .92f);
            cfg.toon_power = 1.0f;
            cfg.edge_size = 1f;
            cfg.edge_power = 1.6f;
            cfg.wobb_tex = Load("Wobbing00.png");
            cfg.wobb_scale = 2f;
            cfg.wobb_power = .002f;
            cfg.paper_configs.Clear();
            cfg.paper_configs.Add(new Toon.Config.PaperConfig
            {
                paper_tex = Load("TurbulenceFLowLayer.png"), paper_scale = .5f, paper_power = .30f
            });
            cfg.paper_configs.Add(new Toon.Config.PaperConfig
            {
                paper_tex = Load("Shiroishi_washi_letter_paper_seamless.png"), paper_scale = 1.5f, paper_power = .40f
            });
            var so = new SerializedObject(toon);
            var light = GameObject.Find("Late sun");
            if (light != null) so.FindProperty("assets.light").objectReferenceValue = light.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static string Copy(string target)
        {
            if (!File.Exists(StagePath)) StageLayout.Build();
            if (File.Exists(target)) AssetDatabase.DeleteAsset(target);
            if (!AssetDatabase.CopyAsset(StagePath, target)) throw new IOException("copy stage failed");
            return target;
        }

        [MenuItem("Tools/11days/Strata/Rebuild watercolor stage")]
        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(Copy(WcPath));
            var cam = Camera.main;
            if (cam == null) throw new IOException("stage camera missing");
            var toon = cam.GetComponent<Toon>();
            if (toon == null) toon = cam.gameObject.AddComponent<Toon>();
            var cfg = toon.CurrConfig;
            cfg.toon_warm = new Color(.653f, .607f, .471f);
            cfg.toon_cool = new Color(0f, .306f, .682f);
            cfg.toon_power = 1.5f;
            cfg.edge_size = 3f;
            cfg.edge_power = 5f;
            cfg.wobb_tex = Load("Wobbing00.png");
            cfg.wobb_scale = 2f;
            cfg.wobb_power = 5f;
            cfg.paper_configs.Clear();
            cfg.paper_configs.Add(new Toon.Config.PaperConfig
            {
                paper_tex = Load("TurbulenceFLowLayer.png"), paper_scale = .5f, paper_power = 1f
            });
            cfg.paper_configs.Add(new Toon.Config.PaperConfig
            {
                paper_tex = Load("Shiroishi_washi_letter_paper_seamless.png"), paper_scale = 1.5f, paper_power = 2f
            });
            var so = new SerializedObject(toon);
            var light = GameObject.Find("Late sun");
            if (light != null) so.FindProperty("assets.light").objectReferenceValue = light.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, WcPath);
            Debug.Log("[WatercolorStage] built " + WcPath);
        }

        [MenuItem("Tools/11days/Strata/Rebuild wc soft")]
        public static void BuildSoft()
        {
            var scene = EditorSceneManager.OpenScene(Copy(SoftPath));
            var cam = Camera.main;
            var toon = cam.GetComponent<Toon>();
            if (toon == null) toon = cam.gameObject.AddComponent<Toon>();
            Configure(toon);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SoftPath);
            Debug.Log("[WatercolorStage] built " + SoftPath);
        }

        [MenuItem("Tools/11days/Strata/Rebuild wc terrain")]
        public static void BuildTerrain() => BuildScoped(TerrainPath, false);

        [MenuItem("Tools/11days/Strata/Rebuild wc buildings")]
        public static void BuildBuildings() => BuildScoped(BuildingsPath, true);

        static void BuildScoped(string target, bool washSprites)
        {
            var scene = EditorSceneManager.OpenScene(Copy(target));
            var cam = Camera.main;
            if (cam == null) throw new IOException("stage camera missing");
            foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
            {
                if (!r.sharedMaterial) continue;
                var n = r.sharedMaterial.shader.name;
                if (n == "11days/Strata/Gouache" || n == "11days/Strata/Shallows") r.gameObject.layer = 8;
            }
            cam.cullingMask = 0;
            var rig = cam.GetComponent<StageComposite>();
            if (rig == null) rig = cam.gameObject.AddComponent<StageComposite>();
            var bg = Make(cam, "Scenery camera", 1 << 8, cam.backgroundColor, 0);
            var fg = Make(cam, "Sprite camera", ~(1 << 8), new Color(0, 0, 0, 0), 1);
            var wash = bg.gameObject.AddComponent<Toon>();
            Configure(wash);
            rig.scenery = bg;
            rig.sprites = fg;
            rig.paper = washSprites ? Load("TurbulenceFLowLayer.png") : null;
            rig.paperScale = .5f;
            rig.paperPower = .3f;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, target);
            Debug.Log("[WatercolorStage] built " + target + " wash=" + washSprites);
        }

        static Camera Make(Camera parent, string name, int mask, Color clear, int depth)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var c = go.AddComponent<Camera>();
            c.cullingMask = mask;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = clear;
            c.depth = depth;
            c.orthographic = parent.orthographic;
            c.orthographicSize = parent.orthographicSize;
            c.fieldOfView = parent.fieldOfView;
            c.nearClipPlane = parent.nearClipPlane;
            c.farClipPlane = parent.farClipPlane;
            c.enabled = false;
            var sync = go.AddComponent<CameraSync>();
            sync.source = parent;
            return c;
        }
    }
}
