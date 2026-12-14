// WaterlineMenuEditor.cs
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

public static class WaterlineMenuEditor
{
    public const string ScenePath = "Assets/Scenes/MainMenu_Waterline.unity";
    private const string TexDir = "Assets/Waterline/Resources/Waterline";

    [MenuItem("Tools/十一日/打开水线主菜单场景")]
    public static void OpenScene()
    {
        if (!System.IO.File.Exists(ScenePath))
        {
            CreateScene();
            return;
        }
        EditorSceneManager.OpenScene(ScenePath);
    }

    [MenuItem("Tools/十一日/重建水线主菜单场景")]
    public static void CreateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.76f, 0.92f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<AudioListener>();

        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var root = new GameObject("[WaterlineMenu]");
        root.AddComponent<WaterlineMenuController>();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Debug.Log("[Waterline] scene created " + ScenePath);
    }

    public static void Setup()
    {
        ConfigureTextures();
        CreateScene();
    }

    [MenuItem("Tools/十一日/配置水线贴图导入")]
    public static void ConfigureTextures()
    {
        AssetDatabase.Refresh();
        Configure("bg_wide", false, true, false, 4096);
        Configure("char_above", true, true, false, 2048);
        Configure("char_above_weights", true, false, true, 2048);
        Configure("char_motion", true, false, true, 2048);
        Configure("flow_mask", true, false, false, 4096);
        Configure("title", true, true, false, 2048);
        ConfigureSprite("dot_soft");
        ConfigureSprite("ring_soft");
        ConfigureSprite("bubble_small");
        ConfigureSprite("droplet");
        ConfigureFont();
        AssetDatabase.Refresh();
        Debug.Log("[Waterline] textures configured");
    }

    private static void Configure(string name, bool alpha, bool srgb, bool readable, int maxSize)
    {
        var importer = AssetImporter.GetAtPath(TexDir + "/" + name + ".png") as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[Waterline] missing texture " + name);
            return;
        }
        importer.textureType = TextureImporterType.Default;
        importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        importer.alphaIsTransparency = false;
        importer.sRGBTexture = srgb;
        importer.isReadable = readable;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = maxSize;
        importer.SaveAndReimport();
    }

    private static void ConfigureFont()
    {
        var importer = AssetImporter.GetAtPath(TexDir + "/Fonts/NotoSerifCJKsc-Light.otf") as TrueTypeFontImporter;
        if (importer == null)
        {
            Debug.LogWarning("[Waterline] missing font");
            return;
        }
        importer.fontSize = 96;
        importer.includeFontData = true;
        importer.SaveAndReimport();
    }

    private static void ConfigureSprite(string name)
    {
        var importer = AssetImporter.GetAtPath(TexDir + "/" + name + ".png") as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[Waterline] missing texture " + name);
            return;
        }
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.sRGBTexture = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 512;
        importer.SaveAndReimport();
    }
}
