// R41: real directional sun for lit materials; the watercolor shaders read the same globals.
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41SunLight : MonoBehaviour
{
    private Light sun;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[R41SunLight]").AddComponent<R41SunLight>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[R41SunLight]").AddComponent<R41SunLight>();
    }

    private void Start()
    {
        sun = gameObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.None;
        sun.renderMode = LightRenderMode.ForcePixel;
    }

    private void Update()
    {
        if (sun == null) return;
        Vector2 dir = DayLighting.LightDir;
        float elev = Mathf.Clamp(DayLighting.SunElevation, 0.08f, 1f);
        Vector3 forward = new Vector3(-dir.x, -dir.y * elev, 0.65f);
        if (forward.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(forward.normalized);
        sun.color = DayLighting.SunColor;
        sun.intensity = 1.15f * DayLighting.SunStrength;
    }
}
