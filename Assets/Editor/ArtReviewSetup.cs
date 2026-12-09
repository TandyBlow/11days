// ArtReviewSetup.cs
// R44 评审环境安装：建筑陈列场景、B1 岛屿候选、Windows 评审构建入口。
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ArtReviewSetup
{
    public const string GalleryScenePath = "Assets/Scenes/ArtReviewGallery.unity";
    private const string B1Source = "ArtSource/R43Island/b1/color.png";
    private const string B1Target = "Assets/Resources/IslandReview/island_B1_rebuild.png";

    [MenuItem("游戏工具 (Game Tools)/美术评审/打开建筑陈列场景")]
    public static void OpenGallery()
    {
        if (!File.Exists(GalleryScenePath))
        {
            Debug.LogWarning("[ArtReview] 陈列场景不存在，先执行“创建建筑陈列场景”。");
            return;
        }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(GalleryScenePath);
    }

    [MenuItem("游戏工具 (Game Tools)/美术评审/创建建筑陈列场景")]
    public static void CreateGallery()
    {
        if (File.Exists(GalleryScenePath))
        {
            Debug.Log("[ArtReview] 陈列场景已存在：" + GalleryScenePath);
            return;
        }
        UnityEngine.SceneManagement.Scene scene =
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var go = new GameObject("ArtReviewGallery");
        go.AddComponent<ArtReviewGallery>();
        // 相机由脚本运行时创建；场景只保留一个入口对象，避免序列化参数漂移。
        EditorSceneManager.SaveScene(scene, GalleryScenePath);
        EditorSceneManager.CloseScene(scene, true);
        AssetDatabase.Refresh();
        Debug.Log("[ArtReview] 已创建 " + GalleryScenePath);
    }

    [MenuItem("游戏工具 (Game Tools)/美术评审/安装 B1 岛屿候选")]
    public static void InstallIslandB1()
    {
        if (!File.Exists(B1Source))
        {
            Debug.LogError("[ArtReview] 缺少 " + B1Source);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(B1Target) ?? "Assets/Resources/IslandReview");
        File.Copy(B1Source, B1Target, true);
        AssetDatabase.ImportAsset(B1Target, ImportAssetOptions.ForceUpdate);

        var ti = AssetImporter.GetAtPath(B1Target) as TextureImporter;
        if (ti == null)
        {
            Debug.LogError("[ArtReview] B1 导入失败：" + B1Target);
            return;
        }
        ti.GetSourceTextureWidthAndHeight(out int width, out int height);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = width / 27.38f;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = true;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 1;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = 4096;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();
        Debug.Log($"[ArtReview] B1 已安装 {width}x{height} ppu={ti.spritePixelsPerUnit:F2} -> {B1Target}");
    }
}
