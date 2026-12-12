// Builds the watercolor variant of the stage scene (display only).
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
        const string Tex = Folder + "Watercolor/Textures/";

        [MenuItem("Tools/11days/Strata/Rebuild watercolor stage")]
        public static void Build()
        {
            if (!File.Exists(StagePath)) StageLayout.Build();
            if (File.Exists(WcPath)) AssetDatabase.DeleteAsset(WcPath);
            if (!AssetDatabase.CopyAsset(StagePath, WcPath)) throw new IOException("copy stage failed");
            var scene = EditorSceneManager.OpenScene(WcPath);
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
            cfg.wobb_tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "Wobbing00.png");
            cfg.wobb_scale = 2f;
            cfg.wobb_power = 5f;
            cfg.paper_configs.Clear();
            cfg.paper_configs.Add(new Toon.Config.PaperConfig
            {
                paper_tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "TurbulenceFLowLayer.png"),
                paper_scale = .5f,
                paper_power = 1f
            });
            cfg.paper_configs.Add(new Toon.Config.PaperConfig
            {
                paper_tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "Shiroishi_washi_letter_paper_seamless.png"),
                paper_scale = 1.5f,
                paper_power = 2f
            });
            var so = new SerializedObject(toon);
            var light = GameObject.Find("Late sun");
            if (light != null) so.FindProperty("assets.light").objectReferenceValue = light.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, WcPath);
            Debug.Log("[WatercolorStage] built " + WcPath);
        }
    }
}
