using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>在岛屿水色区域叠加缓慢流动/反光层，不改变陆地与建筑。</summary>
public class WaterFlowLayer : MonoBehaviour
{
    [Header("水面流动")]
    [SerializeField] private float noiseScale = 16f;
    [SerializeField] private float flowSpeed = 0.02f;
    [SerializeField] private Color earlyFlow = new Color(0.78f, 0.94f, 1f, 1f);
    [SerializeField] private Color lateFlow = new Color(0.95f, 0.78f, 0.72f, 1f);
    [SerializeField] private float earlyIntensity = 0.16f;
    [SerializeField] private float lateIntensity = 0.24f;

    private SpriteRenderer island;
    private SpriteRenderer overlay;
    private Material material;
    private int currentDay = 1;
    private float nextAttempt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[WaterFlow]");
            go.AddComponent<WaterFlowLayer>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[WaterFlow]");
            go.AddComponent<WaterFlowLayer>();
        }
    }

    private void OnEnable()
    {
        GameManager.OnDayStart += HandleDayStart;
    }

    private void OnDisable()
    {
        GameManager.OnDayStart -= HandleDayStart;
    }

    private void Start()
    {
        TryCreate();
    }

    private void Update()
    {
        if (overlay != null || Time.time < nextAttempt) return;
        TryCreate();
    }

    private void TryCreate()
    {
        island = GameObject.Find("island_draw_1")?.GetComponent<SpriteRenderer>();
        if (island == null || island.sprite == null)
        {
            nextAttempt = Time.time + 0.5f;
            return;
        }

        Shader shader = Resources.Load<Shader>("Shaders/WaterFlow");
        if (shader == null)
        {
            Debug.LogWarning("WaterFlow 着色器缺失，水面流动层不启用。");
            enabled = false;
            return;
        }

        var go = new GameObject("WaterFlowOverlay");
        go.transform.SetParent(island.transform, false);
        overlay = go.AddComponent<SpriteRenderer>();
        overlay.sprite = island.sprite;
        overlay.flipX = island.flipX;
        overlay.flipY = island.flipY;
        overlay.sortingLayerID = island.sortingLayerID;
        overlay.sortingOrder = island.sortingOrder + 1;
        overlay.color = Color.white;

        material = new Material(shader);
        material.SetFloat("_Scale", noiseScale);
        material.SetFloat("_Speed", flowSpeed);
        overlay.material = material;
        ApplyDay(currentDay);
    }

    private void HandleDayStart(int day)
    {
        currentDay = day;
        ApplyDay(day);
    }

    private void ApplyDay(int day)
    {
        if (material == null) return;
        float t = Mathf.Clamp01((day - 1) / 8f);
        Color flow = Color.Lerp(earlyFlow, lateFlow, t);
        flow.a = 1f;
        material.SetColor("_FlowColor", flow);
        material.SetFloat("_Intensity", Mathf.Lerp(earlyIntensity, lateIntensity, t));
    }
}
