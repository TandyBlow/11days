// PrologueBuildTool.cs
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PrologueBuildTool
{
    public const string TestCompanySuffix = "_WLTest";
    public const string ScenePath = "Assets/Scenes/Prologue.unity";

    [MenuItem("Tools/十一日/准备序章场景与导入")]
    public static void SetupOnly()
    {
        bool ok = false;
        try
        {
            ok = SetupScene() && ConfigureImporters();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PrologueBuild] setup ok=" + ok);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[PrologueBuild] setup failed: " + e);
            ok = false;
        }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool SetupScene()
    {
        if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("PrologueDirector");
        go.AddComponent<PrologueDirector>();
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[PrologueBuild] scene saved=" + saved + " path=" + ScenePath);
        return saved;
    }

    public static bool ConfigureImporters()
    {
        string root = Path.Combine(Application.dataPath, "Prologue/Resources/Prologue");
        if (!Directory.Exists(root)) { Debug.LogError("[PrologueBuild] missing " + root); return false; }
        int tex = 0, aud = 0;
        foreach (string file in Directory.GetFiles(root, "*.png", SearchOption.AllDirectories))
        {
            string assetPath = "Assets" + file.Replace('\\', '/').Substring(Application.dataPath.Replace('\\', '/').Length);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) continue;
            bool dirty = false;
            if (imp.textureType != TextureImporterType.Default) { imp.textureType = TextureImporterType.Default; dirty = true; }
            if (!imp.sRGBTexture) { imp.sRGBTexture = true; dirty = true; }
            if (imp.alphaSource != TextureImporterAlphaSource.FromInput) { imp.alphaSource = TextureImporterAlphaSource.FromInput; dirty = true; }
            if (imp.alphaIsTransparency) { imp.alphaIsTransparency = false; dirty = true; }
            if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (imp.filterMode != FilterMode.Bilinear) { imp.filterMode = FilterMode.Bilinear; dirty = true; }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
            if (imp.maxTextureSize != 4096) { imp.maxTextureSize = 4096; dirty = true; }
            if (imp.npotScale != TextureImporterNPOTScale.None) { imp.npotScale = TextureImporterNPOTScale.None; dirty = true; }
            if (imp.isReadable) { imp.isReadable = false; dirty = true; }
            if (dirty) { imp.SaveAndReimport(); tex++; }
        }
        foreach (string file in Directory.GetFiles(root, "*.wav", SearchOption.AllDirectories))
        {
            string assetPath = "Assets" + file.Replace('\\', '/').Substring(Application.dataPath.Replace('\\', '/').Length);
            var imp = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (imp == null) continue;
            bool dirty = false;
            if (imp.forceToMono) { imp.forceToMono = false; dirty = true; }
            if (imp.loadInBackground) { imp.loadInBackground = false; dirty = true; }
            var s = imp.defaultSampleSettings;
            if (s.loadType != AudioClipLoadType.DecompressOnLoad) { s.loadType = AudioClipLoadType.DecompressOnLoad; dirty = true; }
            if (s.compressionFormat != AudioCompressionFormat.PCM) { s.compressionFormat = AudioCompressionFormat.PCM; dirty = true; }
            if (!s.preloadAudioData) { s.preloadAudioData = true; dirty = true; }
            if (dirty) { imp.defaultSampleSettings = s; imp.SaveAndReimport(); aud++; }
        }
        Debug.Log($"[PrologueBuild] importers updated textures={tex} audio={aud}");
        return true;
    }

    [MenuItem("Tools/十一日/构建序章 Player")]
    public static void Build()
    {
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Windows_Prologue"));
        Directory.CreateDirectory(outDir);
        string origCompany = PlayerSettings.companyName;
        string origProduct = PlayerSettings.productName;
        bool ok = false;
        try
        {
            if (!SetupScene()) throw new System.Exception("scene-setup-failed");
            if (!ConfigureImporters()) throw new System.Exception("importer-setup-failed");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            PlayerSettings.companyName = origCompany + TestCompanySuffix;
            var options = new BuildPlayerOptions
            {
                scenes = new[]
                {
                    "Assets/Scenes/MainMenu_Waterline.unity",
                    "Assets/Scenes/Prologue.unity",
                    "Assets/Scenes/SampleScene.unity"
                },
                locationPathName = Path.Combine(outDir, "11days_prologue.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[PrologueBuild] result={s.result} size={s.totalSize} errors={s.totalErrors} output={options.locationPathName}");
            ok = s.result == BuildResult.Succeeded;
            if (ok)
                File.WriteAllText(Path.Combine(outDir, "waterline_test_build.txt"),
                    "prologue test build; -wlSaveDir required for test modes\n" +
                    "company=" + PlayerSettings.companyName + "\nproduct=" + origProduct + "\n");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[PrologueBuild] build failed: " + e);
            ok = false;
        }
        finally
        {
            PlayerSettings.companyName = origCompany;
            PlayerSettings.productName = origProduct;
            AssetDatabase.SaveAssets();
            Debug.Log($"[PrologueBuild] settings restored company={PlayerSettings.companyName} product={PlayerSettings.productName}");
        }
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
