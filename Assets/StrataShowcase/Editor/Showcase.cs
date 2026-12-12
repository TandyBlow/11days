using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace ElevenDays.Strata
{
    public static class Showcase
    {
        const string Folder = "Assets/StrataShowcase/";
        public const string ScenePath = Folder + "Island.unity";

        [MenuItem("Tools/11days/Strata/Rebuild showcase scene")]
        public static void Build()
        {
            if (SceneManager.GetSceneByPath(ScenePath).isLoaded)
                throw new System.InvalidOperationException("Close Island.unity before rebuilding it.");
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"Island.strata");
            if (!asset) throw new InvalidDataException("Reimport Island.strata before building");
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                PrefabUtility.InstantiatePrefab(asset,scene);
                var cam = new GameObject("Island • 1 Concept  2 Village  3 Orbit").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.backgroundColor = new Color(.36f,.62f,.75f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.nearClipPlane = .06f;
                cam.farClipPlane = 280;
                cam.depthTextureMode = DepthTextureMode.Depth;
                cam.gameObject.AddComponent<AudioListener>();
                var view = cam.gameObject.AddComponent<IslandView>();
                view.placements = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"Footprints.csv");
                view.Concept();
                var sun = new GameObject("Late sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.LookRotation(new Vector3(1,-1.2f,.75f));
                sun.color = new Color(1,.913f,.78f);
                sun.intensity = .77f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = .68f;
                sun.shadowBias = .032f;
                sun.shadowNormalBias = .32f;
                RenderSettings.sun = sun;
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.49f,.54f,.62f);
                RenderSettings.ambientEquatorColor = new Color(.49f,.47f,.51f);
                RenderSettings.ambientGroundColor = new Color(.42f,.37f,.34f);
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("Could not save island showcase");
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
