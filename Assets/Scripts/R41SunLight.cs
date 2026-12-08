// R41: real directional sun for lit materials; the watercolor shaders read the same globals.
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41SunLight : MonoBehaviour
{
    private Light sun;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!R41Route.Enabled) return;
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
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.75f;
        sun.shadowBias = 0.02f;
        sun.shadowNormalBias = 0.2f;
        sun.shadowNearPlane = 0.2f;
        sun.renderMode = LightRenderMode.ForcePixel;
        RenderSettings.sun = sun;
        QualitySettings.shadowDistance = 30f;
    }

    private void Update()
    {
        if (sun == null) return;
        Vector2 dir = DayLighting.LightDir;
        float elev = Mathf.Clamp(DayLighting.SunElevation, 0.08f, 1f);
        // world "up" is -z (camera side); light must travel away from the camera
        Vector3 forward = new Vector3(-dir.x, -dir.y, 0.85f);
        if (forward.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(forward.normalized);
        sun.color = DayLighting.SunColor;
        sun.intensity = 1.15f * DayLighting.SunStrength;
    }
}
