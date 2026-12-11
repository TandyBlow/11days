// P0 Addressables build: register the copied settings and build the demo content.
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

public static class P0BuildAddressables
{
    public static void Run()
    {
        var so = AssetDatabase.LoadAssetAtPath<AddressableAssetSettingsDefaultObject>(
            "Assets/AddressableAssetsData/DefaultObject.asset");
        if (so != null)
        {
            EditorBuildSettings.AddConfigObject(
                AddressableAssetSettingsDefaultObject.kDefaultConfigObjectName, so, true);
            AssetDatabase.SaveAssets();
        }
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        Debug.Log("[P0BuildAddressables] settings=" + (settings != null ? settings.name : "null"));
        if (settings == null) return;
        AddressableAssetSettings.BuildPlayerContent(out var result);
        Debug.Log("[P0BuildAddressables] output=" + (result != null ? result.OutputPath : "null") +
                  " errors=" + (result != null ? result.Error : "none"));
    }
}
