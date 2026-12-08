// R41: soften decoration outlines/rims so 2D trees and the fountain sit with the watercolor buildings.
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41SpriteStyle : MonoBehaviour
{
    private static Material decorMat;
    private Material source;
    private float scanTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!R41Route.Enabled) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[R41SpriteStyle]").AddComponent<R41SpriteStyle>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[R41SpriteStyle]").AddComponent<R41SpriteStyle>();
    }

    private void Start()
    {
        source = Resources.Load<Material>("Day1CelSprite");
    }

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 1.5f;
        if (decorMat == null && source != null)
        {
            decorMat = new Material(source) { name = "Day1CelSpriteDecor (Runtime)" };
            decorMat.SetFloat("_OutlineWidth", 1.15f);
            decorMat.SetColor("_OutlineColor", new Color(0.26f, 0.21f, 0.17f, 1f));
            decorMat.SetFloat("_RimStrength", 0.20f);
            decorMat.SetFloat("_ToneMix", 0.36f);
        }
        if (decorMat == null) return;
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Decoration) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sharedMaterial != decorMat) sr.sharedMaterial = decorMat;
        }
    }
}
