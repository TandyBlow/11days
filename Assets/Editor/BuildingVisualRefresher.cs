// BuildingVisualRefresher.cs
// 2:1 竖向缩放之后，建筑精灵的高度变了，但 prefab 里的 BoxCollider 和
// InteractionBubble 位置还是旧值。这个工具按当前 Sprite 的 bounds 重算。
//
// 只处理下面这批 2:1 建筑精灵，避免误改道路/农田/装饰物的碰撞盒。

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class BuildingVisualRefresher
{
    private static readonly HashSet<string> TargetSprites = new HashSet<string>
    {
        "Shop_1", "Shop_2", "Shop_3", "Shop_4", "Shop_5", "Shop_6",
        "Resident_01_final", "Resident_02_final", "Resident_03_final",
        "Resident_04_final", "Resident_05_final", "Resident_07_final",
    };

    [MenuItem("游戏工具 (Game Tools)/刷新 2:1 建筑碰撞盒和气泡", false, 30)]
    public static void RefreshAll()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Buildings" });
        int changed = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null || !TargetSprites.Contains(sr.sprite.name))
            {
                PrefabUtility.UnloadPrefabContents(root);
                continue;
            }

            Bounds bounds = sr.sprite.bounds;
            string spriteName = sr.sprite.name;
            var box = root.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.size = new Vector3(bounds.size.x, bounds.size.y, 0.2f);
                box.center = new Vector3(bounds.center.x, bounds.center.y, 0f);
            }

            Transform bubble = root.transform.Find("InteractionBubble");
            if (bubble != null)
            {
                SpriteRenderer bubbleSr = bubble.GetComponent<SpriteRenderer>();
                float bubbleHeight = bubbleSr != null && bubbleSr.sprite != null
                    ? bubbleSr.sprite.bounds.size.y
                    : 0f;
                bubble.localPosition = new Vector3(0f, bounds.size.y - bubbleHeight, 0f);
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            changed++;
            Debug.Log($"刷新建筑视觉：{path}（sprite {spriteName}，高 {bounds.size.y:F3}）");
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"完成：刷新了 {changed} 个建筑 prefab。");
    }
}
