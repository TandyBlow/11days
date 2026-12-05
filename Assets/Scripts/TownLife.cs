// TownLife.cs
using UnityEngine;
using UnityEngine.SceneManagement;

/// 给已完工的住宅挂炊烟，让城镇在玩家不操作时也有呼吸。
public class TownLife : MonoBehaviour
{
    private float scanTimer;
    private float crowdTimer;
    private int extraWalkers;
    private Sprite villagerSprite;
    private bool walkersSpawned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[TownLife]");
            go.AddComponent<TownLife>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[TownLife]");
            go.AddComponent<TownLife>();
        }
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.CurrentState != GameState.Normal) return;
        if (!walkersSpawned && gm.day >= 2)
        {
            walkersSpawned = true;
            Sprite sprite = Resources.Load<Sprite>("Town/villager");
            villagerSprite = sprite;
            if (sprite != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    var go = new GameObject("Villager" + i);
                    go.AddComponent<TownWalker>().Init(sprite);
                }
                for (int i = 0; i < 2; i++)
                {
                    var go = new GameObject("Shopper" + i);
                    go.AddComponent<TownWalker>().Init(sprite, true);
                }
                for (int i = 0; i < 2; i++)
                {
                    var go = new GameObject("Farmer" + i);
                    go.AddComponent<TownWalker>().Init(sprite, false, true);
                }
            }
        }
        // 人口越多街上越热闹：每 10 人加 1 名居民，最多 4 名
        crowdTimer -= Time.deltaTime;
        if (crowdTimer <= 0f && walkersSpawned)
        {
            crowdTimer = 2.5f;
            int target = Mathf.Clamp((gm.population - 10) / 10, 0, 4);
            while (extraWalkers < target && villagerSprite != null)
            {
                var go = new GameObject("VillagerExtra" + extraWalkers);
                go.AddComponent<TownWalker>().Init(villagerSprite);
                extraWalkers++;
            }
        }
        scanTimer -= Time.deltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 2f;
        foreach (BuildingInstance b in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Residential) continue;
            if (b.IsUnderConstruction || b.GetComponent<ChimneySmoke>() != null) continue;
            b.gameObject.AddComponent<ChimneySmoke>();
        }
        foreach (BuildingInstance b in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Commercial) continue;
            if (b.IsUnderConstruction || b.transform.Find("WindowGlow") != null) continue;
            AddWindowGlow(b, new Color(1f, 0.80f, 0.45f, 0.28f),
                new Vector3(0f, 0.24f, 0f), new Vector3(0.62f, 0.36f, 1f));
        }
        // 住宅窗光弱一档；亮度由 DayLighting 按时段统一调
        foreach (BuildingInstance b in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Residential) continue;
            if (b.IsUnderConstruction || b.transform.Find("WindowGlow") != null) continue;
            AddWindowGlow(b, new Color(1f, 0.84f, 0.52f, 0.20f),
                new Vector3(0f, 0.30f, 0f), new Vector3(0.56f, 0.34f, 1f));
        }
    }

    private static void AddWindowGlow(BuildingInstance b, Color color, Vector3 localPos, Vector3 localScale)
    {
        var go = new GameObject("WindowGlow");
        go.transform.SetParent(b.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = MenuSpriteFactory.CreateSoftDot(32);
        sr.color = color;
        var bsr = b.GetComponent<SpriteRenderer>();
        sr.sortingLayerID = bsr != null ? bsr.sortingLayerID : SortingLayer.NameToID("Building");
        sr.sortingOrder = bsr != null ? bsr.sortingOrder + 1 : 32000;
        go.AddComponent<WindowGlow>();
    }
}
