// TownLife.cs
using UnityEngine;
using UnityEngine.SceneManagement;

/// 给已完工的住宅挂炊烟，让城镇在玩家不操作时也有呼吸。
public class TownLife : MonoBehaviour
{
    private float scanTimer;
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
    }
}
