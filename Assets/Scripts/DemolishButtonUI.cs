// DemolishButtonUI.cs
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 拆除模式的开关按钮。
/// 按钮本体是红色圆形图标，和“建造”同一套底板但更小、层级更低。
/// 颜色由本脚本独占（Button 的 ColorTint 关掉），按下反馈用缩放，避免两套染色互相打架。
/// </summary>
public class DemolishButtonUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image targetImage;

    [Header("染色")]
    [SerializeField] private Color normalColor = Color.white;
    [Tooltip("拆除模式开启时按钮本体的染色，需要在红色图标上依然看得出变化")]
    [SerializeField] private Color activeColor = new Color(1f, 0.82f, 0.68f, 1f);
    [Tooltip("没有可拆建筑时的样子")]
    [SerializeField] private Color disabledColor = new Color(1f, 1f, 1f, 0.45f);

    [Header("按下反馈")]
    [SerializeField] private float pressScale = 0.9f;
    [SerializeField] private float pressSeconds = 0.12f;

    [Header("可用性检查")]
    [Tooltip("场上没有可拆建筑时按钮置灰。建筑数量会随建造/拆除变化，所以定时复查而不是只在状态切换时查。")]
    [SerializeField] private float checkInterval = 0.25f;

    private float nextCheckTime;
    private bool lastUsable;
    private bool lastActive;
    private bool colorApplied;
    private Coroutine punchRoutine;
    private TMPro.TextMeshProUGUI label;

    private void Awake()
    {
        if (button == null) button = GetComponent<Button>();
        if (targetImage == null) targetImage = GetComponent<Image>();
        label = GetComponentInChildren<TMPro.TextMeshProUGUI>(true);

        // 颜色下面自己管，交给 Button 的 ColorTint 会每 0.25 秒被覆盖回去
        if (button != null) button.transition = Selectable.Transition.None;
    }

    private void OnEnable()
    {
        if (button != null) button.onClick.AddListener(OnClicked);
        GameManager.OnGameStateChanged += HandleStateChanged;
        nextCheckTime = 0f;
        colorApplied = false;
        Refresh();
    }

    private void OnDisable()
    {
        if (button != null) button.onClick.RemoveListener(OnClicked);
        GameManager.OnGameStateChanged -= HandleStateChanged;
    }

    private void Update()
    {
        UpdateVisibility();

        if (Time.unscaledTime < nextCheckTime) return;
        nextCheckTime = Time.unscaledTime + Mathf.Max(0.05f, checkInterval);
        Refresh();
    }

    /// 建造菜单从底部滑上来时会盖住右下角，这时候拆除按钮没有意义，直接让位。
    private void UpdateVisibility()
    {
        bool visible = !BuildMenuUI.IsAnyMenuOpen;
        if (button != null) button.enabled = visible;
        if (targetImage != null) targetImage.enabled = visible;
        if (label != null) label.enabled = visible;
    }

    private void OnClicked()
    {
        PlayPunch();

        BuildManager manager = BuildManager.Instance != null ? BuildManager.Instance : FindObjectOfType<BuildManager>();
        if (manager == null) return;

        manager.ToggleDemolishMode();
        Refresh();
    }

    private void HandleStateChanged(GameState state)
    {
        nextCheckTime = 0f;
        Refresh();
    }

    private void Refresh()
    {
        GameManager gameManager = GameManager.Instance;
        BuildManager buildManager = BuildManager.Instance != null ? BuildManager.Instance : FindObjectOfType<BuildManager>();

        bool hasTarget = HasDemolishableBuilding(buildManager);
        bool usable = gameManager != null && gameManager.CurrentState == GameState.Normal && hasTarget;

        // 拆光了还停在拆除模式里，玩家会以为自己点不动界面
        if (!hasTarget && buildManager != null && buildManager.IsInDemolishMode)
        {
            buildManager.ExitDemolishMode();
        }

        if (button != null && button.interactable != usable) button.interactable = usable;

        bool active = buildManager != null && buildManager.IsInDemolishMode;
        if (!colorApplied || usable != lastUsable || active != lastActive)
        {
            lastUsable = usable;
            lastActive = active;
            colorApplied = true;
            if (targetImage != null)
            {
                targetImage.color = !usable ? disabledColor : (active ? activeColor : normalColor);
            }
        }
    }

    private void PlayPunch()
    {
        if (!isActiveAndEnabled) return;
        if (punchRoutine != null) StopCoroutine(punchRoutine);
        punchRoutine = StartCoroutine(PunchRoutine());
    }

    private IEnumerator PunchRoutine()
    {
        Transform t = transform;
        float timer = 0f;
        while (timer < pressSeconds)
        {
            timer += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(timer / pressSeconds);
            t.localScale = Vector3.one * Mathf.LerpUnclamped(pressScale, 1f, k * k);
            yield return null;
        }
        t.localScale = Vector3.one;
        punchRoutine = null;
    }

    private static bool HasDemolishableBuilding(BuildManager buildManager)
    {
        if (buildManager == null) return false;
        GridSystem grid = buildManager.GetGrid();
        if (grid == null) return false;

        List<PlacedObject> placedObjects = grid.GetAllPlacedObjects();
        if (placedObjects == null) return false;

        // 喷泉是固定锚点，拆不掉，只有它的时候按钮必须是灰的
        BuildingData fountain = buildManager.FountainBuildingData;
        foreach (PlacedObject placedObject in placedObjects)
        {
            if (placedObject == null) continue;
            BuildingData data = placedObject.GetBuildingData();
            if (data != null && data != fountain) return true;
        }
        return false;
    }
}
